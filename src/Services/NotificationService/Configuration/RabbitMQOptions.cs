namespace NotificationService.Configuration;

public sealed class RabbitMQOptions
{
    public const string SectionName = "RabbitMQ";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    // How many unacknowledged messages the broker may push to this consumer.
    public ushort PrefetchCount { get; set; } = 10;

    // How many times a message may fail before it is dead-lettered.
    public int MaxRetries { get; set; } = 3;

    // How long a failed message waits in the retry queue before it is redelivered.
    public int RetryDelayMilliseconds { get; set; } = 10_000;

    // How long the consumer waits before reconnecting to the broker.
    public int ReconnectDelayMilliseconds { get; set; } = 5_000;
}
