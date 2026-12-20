using Microsoft.Extensions.Options;
using TodoApi.Endpoints;

namespace TodoApi.Observability;

/// <summary>
/// Randomly slows down or fails /api requests, so the dashboards, logs and alerts have
/// real errors and latency to show during the demo.
/// </summary>
public sealed class ChaosMiddleware(RequestDelegate next, IOptionsMonitor<ChaosOptions> options, ILogger<ChaosMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments(EndpointPaths.Api))
        {
            // CurrentValue re-reads configuration, so the rates can change without a rebuild.
            var chaos = options.CurrentValue;

            if (Happens(chaos.SlowRate))
            {
                logger.LogInformation("Chaos: delaying {Path} by {DelayMs} ms", context.Request.Path.Value, chaos.SlowDelayMs);
                await Task.Delay(chaos.SlowDelayMs, context.RequestAborted);
            }

            if (Happens(chaos.ErrorRate))
            {
                throw new ChaosException($"Simulated failure for {context.Request.Method} {context.Request.Path}");
            }
        }

        await next(context);
    }

    private static bool Happens(double probability) => probability > 0 && Random.Shared.NextDouble() < probability;
}
