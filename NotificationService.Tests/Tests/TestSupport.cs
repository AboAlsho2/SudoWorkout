using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NotificationService.Contracts;
using NotificationService.Idempotency;
using NotificationService.Messaging;
using NotificationService.Notifications;

namespace NotificationService.Tests;

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed class RecordingNotificationChannel : INotificationChannel
{
    public List<NotificationMessage> Messages { get; } = [];

    public Exception? FailureToThrow { get; set; }

    public string Name => "recording";

    public Task SendAsync(
        NotificationMessage message,
        CancellationToken cancellationToken = default)
    {
        if (FailureToThrow is not null)
        {
            throw FailureToThrow;
        }

        Messages.Add(message);

        return Task.CompletedTask;
    }
}

internal static class TestMessages
{
    public static readonly DateTimeOffset CompletedAtUtc =
        new(2026, 12, 11, 9, 30, 0, TimeSpan.Zero);

    public static TrainingSessionCompletedEvent CreateEvent(
        Guid? eventId = null,
        int trainingSessionId = 42,
        Guid? memberId = null,
        int workoutPlanId = 7)
    {
        return new TrainingSessionCompletedEvent(
            eventId ?? Guid.Parse("11111111-1111-1111-1111-111111111111"),
            trainingSessionId,
            memberId ?? Guid.Parse("22222222-2222-2222-2222-222222222222"),
            workoutPlanId,
            CompletedAtUtc);
    }

    public static byte[] Serialize(TrainingSessionCompletedEvent message)
    {
        return JsonSerializer.SerializeToUtf8Bytes(message);
    }

    public static TrainingSessionCompletedHandler CreateHandler(
        RecordingNotificationChannel channel,
        IProcessedMessageStore? store = null)
    {
        return new TrainingSessionCompletedHandler(
            new TrainingSessionCompletedNotificationRenderer(),
            channel,
            store ?? new InMemoryProcessedMessageStore(TimeProvider.System),
            NullLogger<TrainingSessionCompletedHandler>.Instance);
    }
}
