namespace NotificationService.Contracts;

/// <summary>
/// Local copy of the event published by TrainingService
/// (src/Services/TrainingService/Messaging/TrainingSessionCompletedEvent.cs).
/// Each service keeps its own contract type so it can be deployed on its own;
/// the JSON property names are the contract between the two services.
/// </summary>
public sealed record TrainingSessionCompletedEvent(
    Guid EventId,
    int TrainingSessionId,
    Guid MemberId,
    int WorkoutPlanId,
    DateTimeOffset CompletedAtUtc);
