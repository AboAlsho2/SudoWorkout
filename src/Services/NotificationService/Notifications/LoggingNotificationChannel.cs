namespace NotificationService.Notifications;

/// <summary>
/// Default delivery channel: writes the rendered notification as a structured
/// log line. This project ships no provider credentials, so delivery is
/// deliberately a log; a real channel (SMTP, push, SMS) replaces this
/// registration without touching the consumer.
/// </summary>
public sealed class LoggingNotificationChannel(
    ILogger<LoggingNotificationChannel> logger) : INotificationChannel
{
    public string Name => "log";

    public Task SendAsync(
        NotificationMessage message,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Notification delivered. Channel: {Channel} EventId: {EventId} " +
            "MemberId: {MemberId} Title: {Title} Body: {Body}",
            Name,
            message.EventId,
            message.MemberId,
            message.Title,
            message.Body);

        return Task.CompletedTask;
    }
}
