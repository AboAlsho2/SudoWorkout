namespace NotificationService.Idempotency;

/// <summary>
/// Remembers which events were already handled so a redelivered message does
/// not notify the same member twice.
/// </summary>
public interface IProcessedMessageStore
{
    Task<bool> ContainsAsync(
        string messageKey,
        CancellationToken cancellationToken = default);

    Task MarkProcessedAsync(
        string messageKey,
        CancellationToken cancellationToken = default);
}
