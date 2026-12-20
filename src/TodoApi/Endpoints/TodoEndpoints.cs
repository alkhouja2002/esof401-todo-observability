using Microsoft.AspNetCore.Http.HttpResults;
using TodoApi.Application;
using TodoApi.Domain;

namespace TodoApi.Endpoints;

/// <summary>
/// HTTP layer for /api/todos. Handlers only translate between HTTP and <see cref="ITodoService"/>;
/// the business rules stay in the service.
/// </summary>
public static class TodoEndpoints
{
    public static IEndpointRouteBuilder MapTodoEndpoints(this IEndpointRouteBuilder app)
    {
        var todos = app.MapGroup(EndpointPaths.Todos);

        todos.MapGet("/", GetAll);
        todos.MapGet("/{id:int}", GetById);
        todos.MapPost("/", Create);
        todos.MapDelete("/{id:int}", Delete);

        return app;
    }

    private static Ok<IReadOnlyList<TodoItem>> GetAll(ITodoService service) =>
        TypedResults.Ok(service.GetAll());

    private static Results<Ok<TodoItem>, ProblemHttpResult> GetById(int id, ITodoService service) =>
        service.GetById(id) is { } item
            ? TypedResults.Ok(item)
            : NotFound(id);

    private static Results<Created<TodoItem>, ValidationProblem> Create(CreateTodoRequest request, ITodoService service)
    {
        var result = service.Create(request);

        return result.IsSuccess
            ? TypedResults.Created($"{EndpointPaths.Todos}/{result.Item.Id}", result.Item)
            : TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["title"] = [result.Error] });
    }

    private static Results<NoContent, ProblemHttpResult> Delete(int id, ITodoService service) =>
        service.Delete(id)
            ? TypedResults.NoContent()
            : NotFound(id);

    private static ProblemHttpResult NotFound(int id) =>
        TypedResults.Problem($"Todo {id} was not found.", statusCode: StatusCodes.Status404NotFound);
}
