namespace NotificationService.Messaging;

/// <summary>
/// Live state of the consumer, reported by /health. Without it a process that
/// lost its broker connection still answers 200 and looks healthy.
/// </summary>
public sealed class ConsumerHealthState(TimeProvider timeProvider)
{
    private readonly object _gate = new();
    private readonly TimeProvider _timeProvider = timeProvider;

    private bool _isConnected;
    private DateTimeOffset? _lastConnectedAtUtc;
    private DateTimeOffset? _lastMessageProcessedAtUtc;
    private long _deliveredCount;
    private long _duplicateCount;
    private long _failedCount;
    private long _deadLetteredCount;
    private string? _lastError;

    public void MarkConnected()
    {
        lock (_gate)
        {
            _isConnected = true;
            _lastConnectedAtUtc = _timeProvider.GetUtcNow();
            _lastError = null;
        }
    }

    public void MarkDisconnected(string? reason)
    {
        lock (_gate)
        {
            _isConnected = false;

            if (!string.IsNullOrWhiteSpace(reason))
            {
                _lastError = reason;
            }
        }
    }

    public void RecordDelivered()
    {
        lock (_gate)
        {
            _deliveredCount++;
            _lastMessageProcessedAtUtc = _timeProvider.GetUtcNow();
        }
    }

    public void RecordDuplicate()
    {
        lock (_gate)
        {
            _duplicateCount++;
            _lastMessageProcessedAtUtc = _timeProvider.GetUtcNow();
        }
    }

    public void RecordFailure(string? reason)
    {
        lock (_gate)
        {
            _failedCount++;

            if (!string.IsNullOrWhiteSpace(reason))
            {
                _lastError = reason;
            }
        }
    }

    public void RecordDeadLettered(string? reason)
    {
        lock (_gate)
        {
            _deadLetteredCount++;

            if (!string.IsNullOrWhiteSpace(reason))
            {
                _lastError = reason;
            }
        }
    }

    public ConsumerHealthSnapshot Snapshot()
    {
        lock (_gate)
        {
            return new ConsumerHealthSnapshot(
                _isConnected,
                _lastConnectedAtUtc,
                _lastMessageProcessedAtUtc,
                _deliveredCount,
                _duplicateCount,
                _failedCount,
                _deadLetteredCount,
                _lastError);
        }
    }
}

public sealed record ConsumerHealthSnapshot(
    bool IsConnected,
    DateTimeOffset? LastConnectedAtUtc,
    DateTimeOffset? LastMessageProcessedAtUtc,
    long DeliveredCount,
    long DuplicateCount,
    long FailedCount,
    long DeadLetteredCount,
    string? LastError);
