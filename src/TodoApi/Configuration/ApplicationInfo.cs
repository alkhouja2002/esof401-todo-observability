using Microsoft.Extensions.Options;

namespace TodoApi.Configuration;

/// <summary>Identity of the running instance, shared by /health, the startup log and the app_info metric.</summary>
public sealed class ApplicationInfo(IOptions<StudentOptions> student, TimeProvider timeProvider)
{
    private readonly TimeProvider _timeProvider = timeProvider;

    public string ServiceName => "todo-api";

    public string Version { get; } = typeof(ApplicationInfo).Assembly.GetName().Version?.ToString(3) ?? "unknown";

    public StudentOptions Student { get; } = student.Value;

    public DateTimeOffset StartedAt { get; } = timeProvider.GetUtcNow();

    public TimeSpan Uptime => _timeProvider.GetUtcNow() - StartedAt;
}
