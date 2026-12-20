namespace TodoApi.Application;

/// <summary>Input for creating a to-do item: the JSON body of POST /api/todos.</summary>
/// <param name="Title">Nullable on purpose: a client may send no title, and the service must reject it.</param>
/// <param name="IsDone">Optional; a new item is not done unless the client says so.</param>
public sealed record CreateTodoRequest(string? Title, bool IsDone = false);