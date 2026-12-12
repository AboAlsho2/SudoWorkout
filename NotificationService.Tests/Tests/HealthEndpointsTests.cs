using NotificationService.Endpoints;
using NotificationService.Messaging;

namespace NotificationService.Tests;

public class HealthEndpointsTests
{
    [Fact]
    public void ConnectedConsumer_ReportsHealthy()
    {
        var health = new ConsumerHealthState(TimeProvider.System);
        health.MarkConnected();
        health.RecordDelivered();

        var (statusCode, report) = HealthEndpoints.BuildHealthReport(health);

        Assert.Equal(200, statusCode);
        Assert.Equal("Healthy", report.Status);
        Assert.True(report.ConsumerConnected);
        Assert.Equal(1, report.DeliveredCount);
    }

    [Fact]
    public void DisconnectedConsumer_ReportsDegraded()
    {
        var health = new ConsumerHealthState(TimeProvider.System);
        health.MarkDisconnected("broker unreachable");

        var (statusCode, report) = HealthEndpoints.BuildHealthReport(health);

        Assert.Equal(503, statusCode);
        Assert.Equal("Degraded", report.Status);
        Assert.False(report.ConsumerConnected);
        Assert.Equal("broker unreachable", report.LastError);
    }
}
