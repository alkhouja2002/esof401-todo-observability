using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TodoApi.Configuration;

namespace TodoApi.Health;

/// <summary>Writes GET /health as readable JSON instead of the default plain "Healthy" text.</summary>
public static class HealthResponseWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    // The signature is fixed by HealthCheckOptions.ResponseWriter, so services come from RequestServices.
    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        var app = context.RequestServices.GetRequiredService<ApplicationInfo>();

        var body = new
        {
            status = report.Status.ToString(),
            service = app.ServiceName,
            version = app.Version,
            student = new { name = app.Student.Name, id = app.Student.Id },
            uptimeSeconds = (long)app.Uptime.TotalSeconds,
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                description = entry.Value.Description,
                data = entry.Value.Data,
            }),
        };

        context.Response.ContentType = "application/json";
        return context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonOptions));
    }
}
