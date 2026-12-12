using System.Collections.Concurrent;

namespace NotificationService.Idempotency;

/// <summary>
/// In-process dedupe store. It stops duplicates inside one running instance
/// (retries, redeliveries, duplicate deliveries), but it is lost on restart and
/// is not shared between instances. A durable store (a processed-messages table
/// or Redis) implements this same interface when the service runs with more
/// than one replica.
/// </summary>
public sealed class InMemoryProcessedMessageStore(TimeProvider timeProvider)
    : IProcessedMessageStore
{
    private const int MaxEntries = 10_000;
    private static readonly TimeSpan Retention = TimeSpan.FromHours(24);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _processed =
        new(StringComparer.Ordinal);

    private readonly TimeProvider _timeProvider = timeProvider;

    public Task<bool> ContainsAsync(
        string messageKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageKey);

        return Task.FromResult(_processed.ContainsKey(messageKey));
    }

    public Task MarkProcessedAsync(
        string messageKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageKey);

        _processed[messageKey] = _timeProvider.GetUtcNow();

        if (_processed.Count > MaxEntries)
        {
            PruneExpiredEntries();
        }

        return Task.CompletedTask;
    }

    private void PruneExpiredEntries()
    {
        var threshold = _timeProvider.GetUtcNow() - Retention;

        foreach (var entry in _processed)
        {
            if (entry.Value < threshold)
            {
                _processed.TryRemove(entry.Key, out _);
            }
        }
    }
}
