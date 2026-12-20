using TodoApi.Application;

namespace TodoApi.Tests.Fakes;

/// <summary>Remembers the calls instead of exporting them, so tests can assert on the metrics.</summary>
public sealed class FakeTodoMetrics : ITodoMetrics
{
    public int CreatedCount { get; private set; }

    public int? LastReportedCount { get; private set; }

    public void TodoCreated() => CreatedCount++;

    public void TodoCountChanged(int currentCount) => LastReportedCount = currentCount;
}
