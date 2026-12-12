using NotificationService.Messaging;

namespace NotificationService.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(
        this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", (ConsumerHealthState health) =>
        {
            var (statusCode, report) = BuildHealthReport(health);

            return Results.Json(report, statusCode: statusCode);
        });

        return app;
    }

    /// <summary>
    /// 200 while the consumer holds a broker connection, 503 when it does not,
    /// so a container or load balancer stops sending traffic to a consumer
    /// that is not consuming.
    /// </summary>
    public static (int StatusCode, HealthReport Report) BuildHealthReport(
        ConsumerHealthState health)
    {
        ArgumentNullException.ThrowIfNull(health);

        var snapshot = health.Snapshot();

        var report = new HealthReport(
            snapshot.IsConnected ? "Healthy" : "Degraded",
            "NotificationService",
            snapshot.IsConnected,
            snapshot.LastConnectedAtUtc,
            snapshot.LastMessageProcessedAtUtc,
            snapshot.DeliveredCount,
            snapshot.DuplicateCount,
            snapshot.FailedCount,
            snapshot.DeadLetteredCount,
            snapshot.LastError);

        var statusCode = snapshot.IsConnected
            ? StatusCodes.Status200OK
            : StatusCodes.Status503ServiceUnavailable;

        return (statusCode, report);
    }
}

public sealed record HealthReport(
    string Status,
    string Service,
    bool ConsumerConnected,
    DateTimeOffset? LastConnectedAtUtc,
    DateTimeOffset? LastMessageProcessedAtUtc,
    long DeliveredCount,
    long DuplicateCount,
    long FailedCount,
    long DeadLetteredCount,
    string? LastError);
