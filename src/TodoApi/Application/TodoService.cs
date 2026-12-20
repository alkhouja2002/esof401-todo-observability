using TodoApi.Domain;

namespace TodoApi.Application;

/// <summary>
/// Implements the to-do use cases: validates input, uses the repository, records business metrics
/// and writes business log events. It knows nothing about HTTP, JSON or Prometheus.
/// </summary>
public sealed class TodoService(
    ITodoRepository repository,
    ITodoMetrics metrics,
    ILogger<TodoService> logger) : ITodoService
{
    public IReadOnlyList<TodoItem> GetAll()
    {
        var items = repository.GetAll();
        logger.LogInformation("Listed {TodoCount} todos", items.Count);
        return items;
    }

    public TodoItem? GetById(int id)
    {
        var item = repository.GetById(id);
        if (item is null)
        {
            logger.LogWarning("Todo {TodoId} not found", id);
        }

        return item;
    }

    public CreateTodoResult Create(CreateTodoRequest request)
    {
        var title = request.Title?.Trim();

        if (string.IsNullOrEmpty(title))
        {
            return Reject("Title is required.");
        }

        if (title.Length > TodoItem.MaxTitleLength)
        {
            return Reject($"Title must be at most {TodoItem.MaxTitleLength} characters.");
        }

        var item = repository.Add(title, request.IsDone);
        metrics.TodoCreated();
        metrics.TodoCountChanged(repository.Count);
        logger.LogInformation("Todo {TodoId} created with title {TodoTitle}", item.Id, item.Title);
        return CreateTodoResult.Success(item);
    }

    public bool Delete(int id)
    {
        if (!repository.Remove(id))
        {
            logger.LogWarning("Delete failed: todo {TodoId} not found", id);
            return false;
        }

        metrics.TodoCountChanged(repository.Count);
        logger.LogInformation("Todo {TodoId} deleted", id);
        return true;
    }

    private CreateTodoResult Reject(string error)
    {
        logger.LogWarning("Validation failed for new todo: {ValidationError}", error);
        return CreateTodoResult.Invalid(error);
    }
}
