using Microsoft.Extensions.DependencyInjection.Extensions;
using TodoApi.Application;
using TodoApi.Configuration;
using TodoApi.Health;
using TodoApi.Infrastructure;
using TodoApi.Observability;

namespace TodoApi.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>Wires every contract used by the to-do feature to its implementation.</summary>
    public static IServiceCollection AddTodoServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        // Singletons: the repository holds the data and the metrics are process-wide,
        // so every request must share the same instance.
        services.AddSingleton<ITodoRepository, InMemoryTodoRepository>();
        services.AddSingleton<ITodoMetrics, PrometheusTodoMetrics>();

        services.AddScoped<ITodoService, TodoService>();

        return services;
    }

    /// <summary>Health checks, error responses, fault injection and the startup app_info publisher.</summary>
    public static IServiceCollection AddObservability(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.Configure<StudentOptions>(configuration.GetSection(StudentOptions.SectionName));
        services.Configure<ChaosOptions>(configuration.GetSection(ChaosOptions.SectionName));

        services.AddSingleton<ApplicationInfo>();
        services.AddHostedService<AppInfoPublisher>();

        services.AddProblemDetails();
        services.AddHealthChecks().AddCheck<TodoRepositoryHealthCheck>("todo-repository");

        return services;
    }
}
