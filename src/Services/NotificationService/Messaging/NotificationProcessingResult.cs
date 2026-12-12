namespace NotificationService.Messaging;

/// <summary>
/// What happened to one message. The consumer maps each outcome to an AMQP
/// action, which is why the handler never touches the channel itself.
/// </summary>
public enum NotificationProcessingOutcome
{
    /// <summary>The notification was delivered and the event recorded.</summary>
    Delivered,

    /// <summary>The event was already handled; nothing was sent again.</summary>
    Duplicate,

    /// <summary>The payload can never be handled (bad JSON or missing data).</summary>
    InvalidMessage,

    /// <summary>Delivery failed in a way that may succeed on a retry.</summary>
    DeliveryFailed
}

public sealed record NotificationProcessingResult(
    NotificationProcessingOutcome Outcome,
    string? Reason = null)
{
    /// <summary>
    /// Permanent failures skip the retry queue: retrying a malformed payload
    /// only delays the dead-letter queue.
    /// </summary>
    public bool IsPermanentFailure =>
        Outcome == NotificationProcessingOutcome.InvalidMessage;
}
