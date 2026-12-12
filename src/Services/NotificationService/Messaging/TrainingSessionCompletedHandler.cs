using System.Text.Json;
using NotificationService.Contracts;
using NotificationService.Idempotency;
using NotificationService.Notifications;

namespace NotificationService.Messaging;

/// <summary>
/// The actual work of the service: decode the event, drop duplicates, render
/// the notification and deliver it. Kept free of RabbitMQ types so it can be
/// unit tested without a broker.
/// </summary>
public sealed class TrainingSessionCompletedHandler(
    ITrainingSessionCompletedNotificationRenderer renderer,
    INotificationChannel channel,
    IProcessedMessageStore processedMessageStore,
    ILogger<TrainingSessionCompletedHandler> logger)
{
    public async Task<NotificationProcessingResult> HandleAsync(
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        TrainingSessionCompletedEvent? message;

        try
        {
            message = JsonSerializer.Deserialize<TrainingSessionCompletedEvent>(
                body.Span);
        }
        catch (JsonException exception)
        {
            logger.LogError(
                exception,
                "Discarding a message that is not a valid " +
                "TrainingSessionCompleted payload.");

            return new NotificationProcessingResult(
                NotificationProcessingOutcome.InvalidMessage,
                "Invalid JSON payload.");
        }

        if (message is null)
        {
            return new NotificationProcessingResult(
                NotificationProcessingOutcome.InvalidMessage,
                "Empty payload.");
        }

        var validationError = Validate(message);

        if (validationError is not null)
        {
            logger.LogError(
                "Discarding an incomplete TrainingSessionCompleted message. " +
                "Reason: {Reason}",
                validationError);

            return new NotificationProcessingResult(
                NotificationProcessingOutcome.InvalidMessage,
                validationError);
        }

        var messageKey = message.EventId.ToString("D");

        if (await processedMessageStore.ContainsAsync(
                messageKey,
                cancellationToken))
        {
            logger.LogInformation(
                "Event {EventId} was already processed. Skipping.",
                message.EventId);

            return new NotificationProcessingResult(
                NotificationProcessingOutcome.Duplicate);
        }

        var notification = renderer.Render(message);

        try
        {
            await channel.SendAsync(notification, cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Delivering the notification for event {EventId} failed.",
                message.EventId);

            return new NotificationProcessingResult(
                NotificationProcessingOutcome.DeliveryFailed,
                exception.Message);
        }

        // Recorded only after a successful send: a crash between the two steps
        // repeats a notification instead of losing one, so a channel must
        // tolerate the same event arriving twice.
        await processedMessageStore.MarkProcessedAsync(
            messageKey,
            cancellationToken);

        logger.LogInformation(
            "Notification for event {EventId} delivered through channel {Channel}.",
            message.EventId,
            channel.Name);

        return new NotificationProcessingResult(
            NotificationProcessingOutcome.Delivered);
    }

    private static string? Validate(TrainingSessionCompletedEvent message)
    {
        if (message.EventId == Guid.Empty)
        {
            return "EventId is missing.";
        }

        if (message.MemberId == Guid.Empty)
        {
            return "MemberId is missing.";
        }

        if (message.TrainingSessionId <= 0)
        {
            return "TrainingSessionId is invalid.";
        }

        if (message.WorkoutPlanId <= 0)
        {
            return "WorkoutPlanId is invalid.";
        }

        if (message.CompletedAtUtc == default)
        {
            return "CompletedAtUtc is missing.";
        }

        return null;
    }
}
