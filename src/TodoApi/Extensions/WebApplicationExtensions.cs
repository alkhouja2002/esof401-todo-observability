using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Prometheus;
using TodoApi.Endpoints;
using TodoApi.Health;
using TodoApi.Observability;

namespace TodoApi.Extensions;

public static class WebApplicationExtensions
{
    /// <summary>
    /// Observability middleware. The order matters: every request passes through these from top to bottom
    /// and the response travels back from bottom to top.
    /// </summary>
    public static WebApplication UseObservability(this WebApplication app)
    {
        app.UseMiddleware<RequestLoggingMiddleware>(); // outermost: logs the final status code and duration
        app.UseRouting();                              // selects the endpoint, so metrics can be labelled by route
        app.UseHttpMetrics();                          // request count + duration histogram per endpoint and status
        app.UseMiddleware<PreserveEndpointMiddleware>(); // keeps the route label on 500s (see the class comment)
        app.UseExceptionHandler();                     // unhandled exception -> HTTP 500 ProblemDetails + Error log
        app.UseMiddleware<ChaosMiddleware>();          // optional fault injection for /api

        return app;
    }

    public static WebApplication MapObservabilityEndpoints(this WebApplication app)
    {
        app.MapHealthChecks(EndpointPaths.Health, new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync });
        app.MapMetrics(EndpointPaths.Metrics);

        return app;
    }
}
