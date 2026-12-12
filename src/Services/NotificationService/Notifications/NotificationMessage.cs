namespace NotificationService.Notifications;

/// <summary>
/// A rendered notification, ready to be delivered by an INotificationChannel.
/// </summary>
public sealed record NotificationMessage(
    Guid EventId,
    Guid MemberId,
    string Title,
    string Body);
