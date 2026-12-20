using System.Diagnostics.CodeAnalysis;
using TodoApi.Domain;

namespace TodoApi.Application;

/// <summary>
/// Outcome of creating a to-do item: either the created item or a validation error, never both.
/// Invalid input is an expected situation, so it is returned as a value instead of thrown as an exception.
/// </summary>
public sealed class CreateTodoResult
{
    private CreateTodoResult(TodoItem? item, string? error)
    {
        Item = item;
        Error = error;
    }

    public TodoItem? Item { get; }

    public string? Error { get; }

    /// <summary>When true the compiler knows Item is not null; when false it knows Error is not null.</summary>
    [MemberNotNullWhen(true, nameof(Item))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Item is not null;

    public static CreateTodoResult Success(TodoItem item) => new(item, null);

    public static CreateTodoResult Invalid(string error) => new(null, error);
}