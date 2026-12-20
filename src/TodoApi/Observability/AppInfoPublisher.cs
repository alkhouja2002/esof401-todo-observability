using Prometheus;
using TodoApi.Configuration;

namespace TodoApi.Observability;

/// <summary>
/// At startup, logs who runs which version and publishes the same data as the app_info metric
/// (value is always 1, the information is in the labels), so it can be shown on the Grafana dashboard.
/// </summary>
public sealed class AppInfoPublisher(ApplicationInfo appInfo, ILogger<AppInfoPublisher> logger) : IHostedService
{
    private readonly Gauge _appInfo = Metrics.CreateGauge(
        "app_info", "Static information about the running application (value is always 1).",
        new GaugeConfiguration { LabelNames = ["version", "student_name", "student_id"] });

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _appInfo.WithLabels(appInfo.Version, appInfo.Student.Name, appInfo.Student.Id).Set(1);

        logger.LogInformation(
            "{ServiceName} {Version} started by {StudentName} ({StudentId})",
            appInfo.ServiceName, appInfo.Version, appInfo.Student.Name, appInfo.Student.Id);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
