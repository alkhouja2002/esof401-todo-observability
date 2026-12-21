using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TodoApi.Tests;

// WebApplicationFactory starts the real app in memory, so the tests call it over HTTP like a client would.
public class TodoApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CreatedTodo_CanBeReadBack()
    {
        var response = await _client.PostAsJsonAsync("/api/todos", new { title = "Write the report" });
        var created = await response.Content.ReadFromJsonAsync<Todo>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var fetched = await _client.GetFromJsonAsync<Todo>($"/api/todos/{created!.Id}");
        Assert.Equal("Write the report", fetched!.Title);
    }

    [Fact]
    public async Task Create_WithoutTitle_ReturnsBadRequest()
    {
        var response = await _client.PostAsJsonAsync("/api/todos", new { title = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_UnknownId_ReturnsNotFound()
    {
        var response = await _client.GetAsync("/api/todos/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesTheTodo()
    {
        var response = await _client.PostAsJsonAsync("/api/todos", new { title = "Temporary" });
        var created = await response.Content.ReadFromJsonAsync<Todo>();

        var delete = await _client.DeleteAsync($"/api/todos/{created!.Id}");
        var getAfterDelete = await _client.GetAsync($"/api/todos/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, getAfterDelete.StatusCode);
    }

    [Fact]
    public async Task Metrics_ShowRequestsAndCreatedTodos()
    {
        await _client.PostAsJsonAsync("/api/todos", new { title = "Counted" });

        var metrics = await _client.GetStringAsync("/metrics");

        Assert.Contains("http_requests_received_total", metrics);
        Assert.Contains("todos_created_total", metrics);
    }
}
