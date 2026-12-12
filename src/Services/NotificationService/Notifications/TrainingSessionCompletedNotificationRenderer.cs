using System.Globalization;
using NotificationService.Contracts;

namespace NotificationService.Notifications;

public sealed class TrainingSessionCompletedNotificationRenderer
    : ITrainingSessionCompletedNotificationRenderer
{
    public const string TitleTemplate = "Training session completed";

    // {0} member, {1} session, {2} plan, {3} completion time.
    public const string BodyTemplate =
        "Member {0} completed training session #{1} " +
        "(workout plan #{2}) on {3:yyyy-MM-dd HH:mm} UTC.";

    public NotificationMessage Render(
        TrainingSessionCompletedEvent trainingSessionCompleted)
    {
        ArgumentNullException.ThrowIfNull(trainingSessionCompleted);

        var body = string.Format(
            CultureInfo.InvariantCulture,
            BodyTemplate,
            trainingSessionCompleted.MemberId,
            trainingSessionCompleted.TrainingSessionId,
            trainingSessionCompleted.WorkoutPlanId,
            // Rendered in UTC: a payload may arrive with any offset, and the
            // template promises UTC.
            trainingSessionCompleted.CompletedAtUtc.ToUniversalTime());

        return new NotificationMessage(
            trainingSessionCompleted.EventId,
            trainingSessionCompleted.MemberId,
            TitleTemplate,
            body);
    }
}
