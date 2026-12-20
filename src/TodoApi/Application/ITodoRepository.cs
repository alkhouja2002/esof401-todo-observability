using TodoApi.Domain;

namespace TodoApi.Application;

/// <summary>
/// Storage contract for to-do items. The Application layer defines what it needs;
/// the Infrastructure layer decides how items are stored (Dependency Inversion Principle).
/// </summary>
public interface ITodoRepository
{
    /// <summary>Number of stored items.</summary>
    int Count { get; }

    IReadOnlyList<TodoItem> GetAll();

    /// <returns>The item, or null when no item has this id.</returns>
    TodoItem? GetById(int id);

    /// <summary>Stores a new item; the repository assigns its id and creation time.</summary>
    TodoItem Add(string title, bool isDone);

    /// <returns>True if the item existed and was removed; false if it was not found.</returns>
    bool Remove(int id);
}