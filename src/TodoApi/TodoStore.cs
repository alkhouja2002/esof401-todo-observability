using System.Collections.Concurrent;

namespace TodoApi;

// Keeps the todos in memory, so they are lost when the app restarts. That is enough for this project.
// ConcurrentDictionary because several requests can use the store at the same time.
public class TodoStore
{
    private readonly ConcurrentDictionary<int, Todo> _todos = new();
    private int _lastId;

    public int Count => _todos.Count;

    public List<Todo> GetAll() => _todos.Values.OrderBy(todo => todo.Id).ToList();

    public Todo? Get(int id) => _todos.GetValueOrDefault(id);

    public Todo Add(string title, bool isDone)
    {
        var id = Interlocked.Increment(ref _lastId); // a thread-safe _lastId++
        var todo = new Todo(id, title, isDone);
        _todos[id] = todo;
        return todo;
    }

    public bool Delete(int id) => _todos.TryRemove(id, out _);
}
