using Microsoft.Extensions.Diagnostics.HealthChecks;
using TodoApi.Application;

namespace TodoApi.Health;

/// <summary>Reports whether the to-do storage answers, with the current item count as extra data.</summary>
public sealed class TodoRepositoryHealthCheck(ITodoRepository repository) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, object> { ["items"] = repository.Count };
        return Task.FromResult(HealthCheckResult.Healthy("To-do repository is reachable.", data));
    }
}
