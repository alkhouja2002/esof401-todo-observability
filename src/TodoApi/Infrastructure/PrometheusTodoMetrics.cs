using Prometheus;
using TodoApi.Application;

namespace TodoApi.Infrastructure;

/// <summary>Business metrics exported through prometheus-net (exposed on /metrics).</summary>
public sealed class PrometheusTodoMetrics : ITodoMetrics
{
    private readonly Counter _createdTotal = Metrics.CreateCounter(
        "todo_items_created_total", "Total number of to-do items created since the application started.");

    private readonly Gauge _currentCount = Metrics.CreateGauge(
        "todo_items_current", "Number of to-do items currently stored.");

    public void TodoCreated() => _createdTotal.Inc();

    public void TodoCountChanged(int currentCount) => _currentCount.Set(currentCount);
}
