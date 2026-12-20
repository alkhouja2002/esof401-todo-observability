namespace TodoApi.Application;

/// <summary>
/// Business metrics reported by the application layer. The Prometheus implementation lives in
/// Infrastructure and unit tests use a fake, so business logic never depends on a metrics library.
/// </summary>
public interface ITodoMetrics
{
    /// <summary>Called once for every successfully created item.</summary>
    void TodoCreated();

    /// <summary>Called after every change, with the number of items now stored.</summary>
    void TodoCountChanged(int currentCount);
}