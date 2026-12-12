using NotificationService.Contracts;

namespace NotificationService.Notifications;

/// <summary>
/// Turns a domain event into the text a person reads.
/// Keeping this separate from delivery is what makes the wording testable.
/// </summary>
public interface ITrainingSessionCompletedNotificationRenderer
{
    NotificationMessage Render(
        TrainingSessionCompletedEvent trainingSessionCompleted);
}
