using System.Diagnostics;
using TodoApi.Endpoints;

namespace TodoApi.Observability;

/// <summary>
/// One structured log line per HTTP request: 2xx/3xx -> Information, 4xx or slow -> Warning, 5xx -> Error.
/// It is the outermost middleware, so it sees the final status code, including 500s set by the exception handler.
/// </summary>
public sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    private static readonly TimeSpan SlowRequestThreshold = TimeSpan.FromSeconds(1);

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsProbe(context.Request.Path))
        {
            await next(context);
            return;
        }

        var start = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            var elapsed = Stopwatch.GetElapsedTime(start);
            var statusCode = context.Response.StatusCode;

            logger.Log(
                ChooseLevel(statusCode, elapsed),
                "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs} ms",
                context.Request.Method,
                context.Request.Path.Value,
                statusCode,
                Math.Round(elapsed.TotalMilliseconds, 1));
        }
    }

    // Prometheus scrapes /metrics and Docker's HEALTHCHECK calls /health every few seconds;
    // logging those probes would bury the real traffic.
    private static bool IsProbe(PathString path) =>
        path.StartsWithSegments(EndpointPaths.Metrics) || path.StartsWithSegments(EndpointPaths.Health);

    private static LogLevel ChooseLevel(int statusCode, TimeSpan elapsed) => statusCode switch
    {
        >= 500 => LogLevel.Error,
        >= 400 => LogLevel.Warning,
        _ when elapsed > SlowRequestThreshold => LogLevel.Warning,
        _ => LogLevel.Information,
    };
}
