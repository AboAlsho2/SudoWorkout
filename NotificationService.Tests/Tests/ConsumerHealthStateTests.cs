using NotificationService.Messaging;

namespace NotificationService.Tests;

public class ConsumerHealthStateTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NewState_IsDisconnected()
    {
        var health = new ConsumerHealthState(new FixedTimeProvider(Now));

        var snapshot = health.Snapshot();

        Assert.False(snapshot.IsConnected);
        Assert.Null(snapshot.LastConnectedAtUtc);
        Assert.Equal(0, snapshot.DeliveredCount);
    }

    [Fact]
    public void MarkConnected_StampsTheConnectionTime()
    {
        var health = new ConsumerHealthState(new FixedTimeProvider(Now));

        health.MarkConnected();

        var snapshot = health.Snapshot();
        Assert.True(snapshot.IsConnected);
        Assert.Equal(Now, snapshot.LastConnectedAtUtc);
    }

    [Fact]
    public void RecordDelivered_CountsAndStampsTheMessageTime()
    {
        var timeProvider = new FixedTimeProvider(Now);
        var health = new ConsumerHealthState(timeProvider);

        health.RecordDelivered();
        health.RecordDelivered();

        var snapshot = health.Snapshot();
        Assert.Equal(2, snapshot.DeliveredCount);
        Assert.Equal(Now, snapshot.LastMessageProcessedAtUtc);
    }

    [Fact]
    public void MarkDisconnected_KeepsCountersAndRecordsTheReason()
    {
        var health = new ConsumerHealthState(new FixedTimeProvider(Now));
        health.MarkConnected();
        health.RecordDelivered();

        health.MarkDisconnected("connection closed");

        var snapshot = health.Snapshot();
        Assert.False(snapshot.IsConnected);
        Assert.Equal(1, snapshot.DeliveredCount);
        Assert.Equal("connection closed", snapshot.LastError);
    }

    [Fact]
    public void RecordDeadLettered_IsCountedSeparately()
    {
        var health = new ConsumerHealthState(new FixedTimeProvider(Now));

        health.RecordDeadLettered("bad payload");

        var snapshot = health.Snapshot();
        Assert.Equal(1, snapshot.DeadLetteredCount);
        Assert.Equal(0, snapshot.DeliveredCount);
        Assert.Equal("bad payload", snapshot.LastError);
    }
}
