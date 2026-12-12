using NotificationService.Notifications;

namespace NotificationService.Tests;

public class NotificationRendererTests
{
    private readonly TrainingSessionCompletedNotificationRenderer _renderer = new();

    [Fact]
    public void Render_UsesThePublishedTitle()
    {
        var notification = _renderer.Render(TestMessages.CreateEvent());

        Assert.Equal(
            TrainingSessionCompletedNotificationRenderer.TitleTemplate,
            notification.Title);
    }

    [Fact]
    public void Render_IncludesSessionPlanAndMember()
    {
        var message = TestMessages.CreateEvent();

        var notification = _renderer.Render(message);

        Assert.Contains(message.MemberId.ToString(), notification.Body);
        Assert.Contains($"#{message.TrainingSessionId}", notification.Body);
        Assert.Contains($"#{message.WorkoutPlanId}", notification.Body);
    }

    [Fact]
    public void Render_ConvertsTheCompletionTimeToUtc()
    {
        var message = TestMessages.CreateEvent() with
        {
            CompletedAtUtc = new DateTimeOffset(
                2026, 12, 11, 11, 30, 0, TimeSpan.FromHours(2))
        };

        var notification = _renderer.Render(message);

        Assert.Contains("2026-12-11 09:30 UTC", notification.Body);
    }

    [Fact]
    public void Render_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => _renderer.Render(null!));
    }
}
