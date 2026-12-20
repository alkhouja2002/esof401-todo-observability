using TodoApi.Domain;

namespace TodoApi.Application;

/// <summary>
/// The use cases of the to-do list. HTTP endpoints depend on this contract, not on the class
/// that implements it, so they stay free of business rules and can be tested with a fake.
/// </summary>
public interface ITodoService
{
    IReadOnlyList<TodoItem> GetAll();

    /// <returns>The item, or null when it does not exist.</returns>
    TodoItem? GetById(int id);

    /// <returns>The created item, or a validation error when the request is invalid.</returns>
    CreateTodoResult Create(CreateTodoRequest request);

    /// <returns>True if the item was deleted; false if it did not exist.</returns>
    bool Delete(int id);
}