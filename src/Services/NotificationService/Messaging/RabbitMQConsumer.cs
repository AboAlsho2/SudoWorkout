using Microsoft.Extensions.Options;
using NotificationService.Configuration;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace NotificationService.Messaging;

/// <summary>
/// Consumes training.session.completed, hands each message to
/// <see cref="TrainingSessionCompletedHandler"/> and maps the outcome to an
/// AMQP action: ack, retry with a delay, or dead-letter.
///
/// The broker topology lives here on purpose: publisher and consumer both
/// declare it, so either side can start first.
/// </summary>
public sealed class RabbitMQConsumer(
    IOptions<RabbitMQOptions> options,
    TrainingSessionCompletedHandler handler,
    ConsumerHealthState health,
    ILogger<RabbitMQConsumer> logger)
    : BackgroundService
{
    private const string MainExchange = "sudo-workout.events";
    private const string MainQueue = "notification.training-session-completed";
    private const string RoutingKey = "training.session.completed";

    private const string RetryExchange = "sudo-workout.retry";
    private const string RetryQueue = "notification.training-session-completed.retry";
    private const string RetryRoutingKey = "training.session.completed.retry";

    private const string DeadLetterExchange = "sudo-workout.dead-letter";
    private const string DeadLetterQueue = "notification.training-session-completed.dlq";
    private const string DeadLetterRoutingKey = "training.session.completed.dead";

    private static readonly TimeSpan ConnectionCheckInterval =
        TimeSpan.FromSeconds(1);

    private readonly RabbitMQOptions _options = options.Value;

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var reconnectDelay = TimeSpan.FromMilliseconds(
            _options.ReconnectDelayMilliseconds);

        // A lost connection must not stop the process: reconnect until the host
        // shuts down. Before this loop, one dropped connection left the service
        // running with no consumer and nothing reported as wrong.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                health.MarkDisconnected(exception.Message);

                logger.LogError(
                    exception,
                    "RabbitMQ consumer stopped unexpectedly. Reconnecting in {ReconnectDelaySeconds}s.",
                    reconnectDelay.TotalSeconds);
            }

            if (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                await Task.Delay(reconnectDelay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        health.MarkDisconnected("Consumer stopped.");
        logger.LogInformation("RabbitMQ consumer is shutting down.");
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.Host,
            Port = _options.Port,
            UserName = _options.Username,
            Password = _options.Password
        };

        await using var connection =
            await factory.CreateConnectionAsync(stoppingToken);

        connection.ConnectionShutdownAsync += (_, eventArgs) =>
        {
            health.MarkDisconnected(eventArgs.ReplyText);

            logger.LogWarning(
                "RabbitMQ connection closed: {ReplyCode} {ReplyText}",
                eventArgs.ReplyCode,
                eventArgs.ReplyText);

            return Task.CompletedTask;
        };

        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true,
            // One message at a time per channel: the channel is not safe for
            // concurrent use, so concurrency stays at one and the prefetch
            // window only buffers messages waiting for their turn.
            consumerDispatchConcurrency: 1);

        await using var channel = await connection.CreateChannelAsync(
            channelOptions,
            stoppingToken);

        await DeclareTopologyAsync(channel, stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: _options.PrefetchCount,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (_, args) =>
        {
            // Nothing escapes this handler: an exception here closes the
            // channel and silently stops consumption.
            try
            {
                await OnMessageReceivedAsync(channel, args, stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                // Leave the delivery unacknowledged; the broker requeues it.
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Unexpected failure while handling a delivery. The channel will be recreated.");

                health.RecordFailure(exception.Message);
            }
        };

        await channel.BasicConsumeAsync(
            queue: MainQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        health.MarkConnected();

        logger.LogInformation(
            "RabbitMQ consumer is listening on {Queue}. Prefetch: {PrefetchCount}, MaxRetries: {MaxRetries}",
            MainQueue,
            _options.PrefetchCount,
            _options.MaxRetries);

        // Watch the connection instead of sleeping forever: a channel closed by
        // the broker would otherwise leave the service idle but "running".
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(ConnectionCheckInterval, stoppingToken);

            if (!connection.IsOpen || !channel.IsOpen)
            {
                throw new InvalidOperationException(
                    "The RabbitMQ connection or channel was closed.");
            }
        }
    }

    private async Task OnMessageReceivedAsync(
        IChannel channel,
        BasicDeliverEventArgs args,
        CancellationToken stoppingToken)
    {
        NotificationProcessingResult result;

        try
        {
            result = await handler.HandleAsync(args.Body, stoppingToken);
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception)
        {
            result = new NotificationProcessingResult(
                NotificationProcessingOutcome.DeliveryFailed,
                exception.Message);
        }

        switch (result.Outcome)
        {
            case NotificationProcessingOutcome.Delivered:
                health.RecordDelivered();
                await AckAsync(channel, args, stoppingToken);
                return;

            case NotificationProcessingOutcome.Duplicate:
                health.RecordDuplicate();
                logger.LogInformation(
                    "Skipping a duplicate delivery. MessageId: {MessageId}",
                    args.BasicProperties.MessageId);
                await AckAsync(channel, args, stoppingToken);
                return;

            case NotificationProcessingOutcome.InvalidMessage:
                health.RecordFailure(result.Reason);
                await DeadLetterAsync(
                    channel,
                    args,
                    result.Reason,
                    stoppingToken);
                return;

            default:
                await RetryOrDeadLetterAsync(
                    channel,
                    args,
                    result.Reason,
                    stoppingToken);
                return;
        }
    }

    private async Task RetryOrDeadLetterAsync(
        IChannel channel,
        BasicDeliverEventArgs args,
        string? reason,
        CancellationToken stoppingToken)
    {
        var headers = MessageHeaders.CopyHeaders(args.BasicProperties.Headers);
        var retryCount = MessageHeaders.GetRetryCount(headers);

        if (retryCount >= _options.MaxRetries)
        {
            await DeadLetterAsync(channel, args, reason, stoppingToken);
            return;
        }

        headers[MessageHeaders.RetryCount] = retryCount + 1;

        await ForwardAsync(
            channel,
            args,
            headers,
            reason,
            RetryExchange,
            RetryRoutingKey,
            stoppingToken);

        health.RecordFailure(reason);

        logger.LogWarning(
            "Message scheduled for retry {Retry}/{MaxRetries}. Reason: {Reason}",
            retryCount + 1,
            _options.MaxRetries,
            reason);
    }

    private async Task DeadLetterAsync(
        IChannel channel,
        BasicDeliverEventArgs args,
        string? reason,
        CancellationToken stoppingToken)
    {
        var headers = MessageHeaders.CopyHeaders(args.BasicProperties.Headers);

        await ForwardAsync(
            channel,
            args,
            headers,
            reason,
            DeadLetterExchange,
            DeadLetterRoutingKey,
            stoppingToken);

        health.RecordDeadLettered(reason);

        logger.LogError(
            "Message moved to the dead-letter queue {Queue}. Reason: {Reason}",
            DeadLetterQueue,
            reason);
    }

    /// <summary>
    /// Republishes the message and only then acknowledges the original, so a
    /// crash between the two steps repeats the message instead of losing it.
    /// </summary>
    private async Task ForwardAsync(
        IChannel channel,
        BasicDeliverEventArgs args,
        IDictionary<string, object?> headers,
        string? reason,
        string exchange,
        string routingKey,
        CancellationToken stoppingToken)
    {
        var properties = new BasicProperties
        {
            ContentType = args.BasicProperties.ContentType ?? "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            MessageId = args.BasicProperties.MessageId ?? Guid.NewGuid().ToString(),
            Type = args.BasicProperties.Type,
            Headers = headers
        };

        var lastError = MessageHeaders.TruncateError(reason);

        if (lastError is not null)
        {
            properties.Headers[MessageHeaders.LastError] = lastError;
        }

        try
        {
            await channel.BasicPublishAsync(
                exchange: exchange,
                routingKey: routingKey,
                mandatory: true,
                basicProperties: properties,
                body: args.Body,
                cancellationToken: stoppingToken);
        }
        catch (Exception publishException)
        {
            logger.LogError(
                publishException,
                "Could not forward the message to {Exchange}/{RoutingKey}. Returning the original delivery to the queue.",
                exchange,
                routingKey);

            health.RecordFailure(publishException.Message);

            try
            {
                await channel.BasicNackAsync(
                    deliveryTag: args.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
            }
            catch (Exception nackException)
            {
                // The channel is unusable: let the failure reach the reconnect
                // loop, which recreates the connection and the consumer.
                logger.LogError(
                    nackException,
                    "Could not return the failed delivery to the queue. Recreating the channel.");

                throw;
            }

            return;
        }

        await AckAsync(channel, args, stoppingToken);
    }

    private static async Task AckAsync(
        IChannel channel,
        BasicDeliverEventArgs args,
        CancellationToken stoppingToken)
    {
        await channel.BasicAckAsync(
            deliveryTag: args.DeliveryTag,
            multiple: false,
            cancellationToken: stoppingToken);
    }

    private async Task DeclareTopologyAsync(
        IChannel channel,
        CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(
            exchange: MainExchange,
            type: ExchangeType.Direct,
            durable: true,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: MainQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: MainQueue,
            exchange: MainExchange,
            routingKey: RoutingKey,
            cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: RetryExchange,
            type: ExchangeType.Direct,
            durable: true,
            cancellationToken: cancellationToken);

        // The TTL is a queue argument, so RabbitMQ refuses to redeclare this
        // queue with a different value: changing RetryDelayMilliseconds means
        // deleting notification.training-session-completed.retry first.
        var retryArguments = new Dictionary<string, object?>
        {
            ["x-message-ttl"] = _options.RetryDelayMilliseconds,
            ["x-dead-letter-exchange"] = MainExchange,
            ["x-dead-letter-routing-key"] = RoutingKey
        };

        await channel.QueueDeclareAsync(
            queue: RetryQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: retryArguments,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: RetryQueue,
            exchange: RetryExchange,
            routingKey: RetryRoutingKey,
            cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: DeadLetterExchange,
            type: ExchangeType.Direct,
            durable: true,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: DeadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: DeadLetterQueue,
            exchange: DeadLetterExchange,
            routingKey: DeadLetterRoutingKey,
            cancellationToken: cancellationToken);
    }
}
