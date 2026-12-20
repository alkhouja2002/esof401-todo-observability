using Microsoft.Extensions.Logging.Abstractions;
using TodoApi.Application;
using TodoApi.Domain;
using TodoApi.Infrastructure;
using TodoApi.Tests.Fakes;

namespace TodoApi.Tests.Unit;

/// <summary>Business rules of <see cref="TodoService"/>, tested without HTTP. xUnit creates a new instance per test.</summary>
public sealed class TodoServiceTests
{
    private readonly InMemoryTodoRepository _repository = new(TimeProvider.System);
    private readonly FakeTodoMetrics _metrics = new();
    private readonly TodoService _service;

    public TodoServiceTests()
    {
        _service = new TodoService(_repository, _metrics, NullLogger<TodoService>.Instance);
    }

    [Fact]
    public void Create_WithValidTitle_StoresTrimmedItemAndRecordsMetrics()
    {
        var result = _service.Create(new CreateTodoRequest("  Buy milk  "));

        Assert.True(result.IsSuccess);
        Assert.Equal("Buy milk", result.Item.Title);
        Assert.Equal(result.Item, _repository.GetById(result.Item.Id));
        Assert.Equal(1, _metrics.CreatedCount);
        Assert.Equal(1, _metrics.LastReportedCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithMissingTitle_IsRejectedAndNothingIsStored(string? title)
    {
        var result = _service.Create(new CreateTodoRequest(title));

        Assert.False(result.IsSuccess);
        Assert.Equal("Title is required.", result.Error);
        Assert.Equal(0, _repository.Count);
        Assert.Equal(0, _metrics.CreatedCount);
    }

    [Fact]
    public void Create_WithTitleAtMaxLength_IsAccepted()
    {
        var result = _service.Create(new CreateTodoRequest(new string('x', TodoItem.MaxTitleLength)));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_WithTitleOverMaxLength_IsRejected()
    {
        var result = _service.Create(new CreateTodoRequest(new string('x', TodoItem.MaxTitleLength + 1)));

        Assert.False(result.IsSuccess);
        Assert.Equal($"Title must be at most {TodoItem.MaxTitleLength} characters.", result.Error);
    }

    [Fact]
    public void Delete_ExistingItem_RemovesItAndReportsNewCount()
    {
        var created = _service.Create(new CreateTodoRequest("Temporary"));
        Assert.True(created.IsSuccess);

        var deleted = _service.Delete(created.Item.Id);

        Assert.True(deleted);
        Assert.Null(_service.GetById(created.Item.Id));
        Assert.Equal(0, _metrics.LastReportedCount);
    }

    [Fact]
    public void Delete_UnknownItem_ReturnsFalse()
    {
        Assert.False(_service.Delete(12345));
    }

    [Fact]
    public void GetAll_ReturnsItemsOrderedById()
    {
        _service.Create(new CreateTodoRequest("First"));
        _service.Create(new CreateTodoRequest("Second"));

        var titles = _service.GetAll().Select(item => item.Title);

        Assert.Equal(["First", "Second"], titles);
    }
}
