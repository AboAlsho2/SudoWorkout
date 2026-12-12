using System.Text;
using NotificationService.Idempotency;
using NotificationService.Messaging;

namespace NotificationService.Tests;

public class TrainingSessionCompletedHandlerTests
{
    [Fact]
    public async Task ValidMessage_DeliversRenderedNotification()
    {
        var channel = new RecordingNotificationChannel();
        var handler = TestMessages.CreateHandler(channel);
        var message = TestMessages.CreateEvent();

        var result = await handler.HandleAsync(
            TestMessages.Serialize(message));

        Assert.Equal(NotificationProcessingOutcome.Delivered, result.Outcome);
        var notification = Assert.Single(channel.Messages);
        Assert.Equal(message.EventId, notification.EventId);
        Assert.Equal(message.MemberId, notification.MemberId);
        Assert.Contains("#42", notification.Body);
        Assert.Contains("#7", notification.Body);
    }

    [Fact]
    public async Task ValidMessage_RecordsTheEventAsProcessed()
    {
        var channel = new RecordingNotificationChannel();
        var store = new InMemoryProcessedMessageStore(TimeProvider.System);
        var handler = TestMessages.CreateHandler(channel, store);
        var message = TestMessages.CreateEvent();

        await handler.HandleAsync(TestMessages.Serialize(message));

        Assert.True(await store.ContainsAsync(message.EventId.ToString("D")));
    }

    [Fact]
    public async Task DuplicateEvent_IsNotDeliveredTwice()
    {
        var channel = new RecordingNotificationChannel();
        var handler = TestMessages.CreateHandler(channel);
        var payload = TestMessages.Serialize(TestMessages.CreateEvent());

        await handler.HandleAsync(payload);
        var second = await handler.HandleAsync(payload);

        Assert.Equal(NotificationProcessingOutcome.Duplicate, second.Outcome);
        Assert.Single(channel.Messages);
    }

    [Fact]
    public async Task InvalidJson_IsRejectedWithoutDelivery()
    {
        var channel = new RecordingNotificationChannel();
        var handler = TestMessages.CreateHandler(channel);

        var result = await handler.HandleAsync(
            Encoding.UTF8.GetBytes("{ this is not json"));

        Assert.Equal(
            NotificationProcessingOutcome.InvalidMessage,
            result.Outcome);
        Assert.Empty(channel.Messages);
    }

    [Fact]
    public async Task NullPayload_IsRejectedWithoutDelivery()
    {
        var channel = new RecordingNotificationChannel();
        var handler = TestMessages.CreateHandler(channel);

        var result = await handler.HandleAsync(Encoding.UTF8.GetBytes("null"));

        Assert.Equal(
            NotificationProcessingOutcome.InvalidMessage,
            result.Outcome);
        Assert.Empty(channel.Messages);
    }

    [Fact]
    public async Task MissingEventId_IsRejectedWithoutDelivery()
    {
        var channel = new RecordingNotificationChannel();
        var handler = TestMessages.CreateHandler(channel);

        var result = await handler.HandleAsync(
            TestMessages.Serialize(
                TestMessages.CreateEvent(eventId: Guid.Empty)));

        Assert.Equal(
            NotificationProcessingOutcome.InvalidMessage,
            result.Outcome);
        Assert.Equal("EventId is missing.", result.Reason);
        Assert.Empty(channel.Messages);
    }

    [Fact]
    public async Task ZeroTrainingSessionId_IsRejectedWithoutDelivery()
    {
        var channel = new RecordingNotificationChannel();
        var handler = TestMessages.CreateHandler(channel);

        var result = await handler.HandleAsync(
            TestMessages.Serialize(
                TestMessages.CreateEvent(trainingSessionId: 0)));

        Assert.Equal(
            NotificationProcessingOutcome.InvalidMessage,
            result.Outcome);
        Assert.Empty(channel.Messages);
    }

    [Fact]
    public async Task ChannelFailure_IsRetryableAndNotRecordedAsProcessed()
    {
        var store = new InMemoryProcessedMessageStore(TimeProvider.System);
        var channel = new RecordingNotificationChannel
        {
            FailureToThrow = new InvalidOperationException("provider down")
        };

        var handler = TestMessages.CreateHandler(channel, store);
        var message = TestMessages.CreateEvent();

        var failed = await handler.HandleAsync(
            TestMessages.Serialize(message));

        Assert.Equal(
            NotificationProcessingOutcome.DeliveryFailed,
            failed.Outcome);
        Assert.False(await store.ContainsAsync(message.EventId.ToString("D")));

        // The retry that follows a transient failure must be able to succeed.
        channel.FailureToThrow = null;

        var retried = await handler.HandleAsync(
            TestMessages.Serialize(message));

        Assert.Equal(NotificationProcessingOutcome.Delivered, retried.Outcome);
        Assert.Single(channel.Messages);
    }
}
