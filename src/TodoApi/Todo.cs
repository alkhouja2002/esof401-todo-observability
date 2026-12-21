namespace TodoApi;

public record Todo(int Id, string Title, bool IsDone);

public record CreateTodoRequest(string? Title, bool IsDone = false);
