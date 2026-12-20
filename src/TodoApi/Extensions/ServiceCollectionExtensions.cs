using TodoApi.Application;
using TodoApi.Infrastructure;

namespace TodoApi.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>Wires every contract used by the to-do feature to its implementation.</summary>
    public static IServiceCollection AddTodoServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        // Singletons: the repository holds the data and the metrics are process-wide,
        // so every request must share the same instance.
        services.AddSingleton<ITodoRepository, InMemoryTodoRepository>();
        services.AddSingleton<ITodoMetrics, PrometheusTodoMetrics>();

        services.AddScoped<ITodoService, TodoService>();

        return services;
    }
}
