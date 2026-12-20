namespace TodoApi.Domain;

/// <summary>
/// A single to-do item. It is immutable: a change creates a new instance
/// instead of modifying this one, so no request can see a half-updated item.
/// </summary>
public sealed record TodoItem(int Id, string Title, bool IsDone, DateTimeOffset CreatedAt)
{
    /// <summary>Business rule: the longest title the application accepts.</summary>
    public const int MaxTitleLength = 200;
}