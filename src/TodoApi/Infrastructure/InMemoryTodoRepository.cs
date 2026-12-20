using System.Collections.Concurrent;
using TodoApi.Application;
using TodoApi.Domain;

namespace TodoApi.Infrastructure;

/// <summary>
/// Thread-safe in-memory storage. Data is lost when the application restarts, which is acceptable here:
/// the assignment is about deployment and observability, not persistence.
/// </summary>
public sealed class InMemoryTodoRepository(TimeProvider timeProvider) : ITodoRepository
{
    private readonly ConcurrentDictionary<int, TodoItem> _items = new();
    private int _lastId;

    public int Count => _items.Count;

    public IReadOnlyList<TodoItem> GetAll() => _items.Values.OrderBy(item => item.Id).ToList();

    public TodoItem? GetById(int id) => _items.GetValueOrDefault(id);

    public TodoItem Add(string title, bool isDone)
    {
        // Interlocked makes "read, add 1, write back" one atomic step,
        // so two simultaneous requests can never receive the same id.
        var id = Interlocked.Increment(ref _lastId);
        var item = new TodoItem(id, title, isDone, timeProvider.GetUtcNow());
        _items[id] = item;
        return item;
    }

    public bool Remove(int id) => _items.TryRemove(id, out _);
}