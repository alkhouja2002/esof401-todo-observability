using Prometheus;
using TodoApi;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<TodoStore>();

var app = builder.Build();
var logger = app.Logger;

var studentName = app.Configuration["StudentName"];

// Share of /api requests that fail on purpose (0 = never, 1 = always).
// Set it with the FAIL_RATE environment variable to see errors in the logs, the dashboard and the alerts.
var failRate = app.Configuration.GetValue<double>("FAIL_RATE");

var todosCreated = Metrics.CreateCounter("todos_created_total", "Number of todos created since the app started.");

app.UseRouting();     // finds the endpoint first, so the metrics know which route each request used
app.UseHttpMetrics(); // counts the requests and measures how long they take

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api") && Random.Shared.NextDouble() < failRate)
    {
        logger.LogError("Simulated failure for {Method} {Path}", context.Request.Method, context.Request.Path);
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return;
    }

    await next(context);
});

app.MapGet("/health", (TodoStore store) => new { status = "Healthy", student = studentName, todos = store.Count });
app.MapMetrics(); // GET /metrics, read by Prometheus

app.MapGet("/api/todos", (TodoStore store) =>
{
    var todos = store.GetAll();
    logger.LogInformation("Listed {Count} todos", todos.Count);
    return todos;
});

app.MapGet("/api/todos/{id:int}", (int id, TodoStore store) =>
{
    var todo = store.Get(id);
    if (todo is null)
    {
        logger.LogWarning("Todo {Id} not found", id);
        return Results.NotFound();
    }

    return Results.Ok(todo);
});

app.MapPost("/api/todos", (CreateTodoRequest request, TodoStore store) =>
{
    if (string.IsNullOrWhiteSpace(request.Title))
    {
        logger.LogWarning("Rejected a todo without a title");
        return Results.BadRequest(new { error = "Title is required." });
    }

    var todo = store.Add(request.Title.Trim(), request.IsDone);
    todosCreated.Inc();
    logger.LogInformation("Created todo {Id}: {Title}", todo.Id, todo.Title);
    return Results.Created($"/api/todos/{todo.Id}", todo);
});

app.MapDelete("/api/todos/{id:int}", (int id, TodoStore store) =>
{
    if (!store.Delete(id))
    {
        logger.LogWarning("Cannot delete todo {Id}: not found", id);
        return Results.NotFound();
    }

    logger.LogInformation("Deleted todo {Id}", id);
    return Results.NoContent();
});

logger.LogInformation("Todo API started by {Student} (fail rate {FailRate})", studentName, failRate);
app.Run();
