namespace NotificationService.Notifications;

/// <summary>
/// The delivery seam. Every channel (log, email, push, SMS) implements this
/// interface, so the consumer never depends on a specific provider.
/// </summary>
public interface INotificationChannel
{
    /// <summary>Channel name used in logs and in the health endpoint.</summary>
    string Name { get; }

    Task SendAsync(
        NotificationMessage message,
        CancellationToken cancellationToken = default);
}
