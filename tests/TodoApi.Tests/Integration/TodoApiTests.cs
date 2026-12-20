using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using TodoApi.Domain;

namespace TodoApi.Tests.Integration;

/// <summary>
/// Starts the real application in memory (same middleware, endpoints and DI setup as in production)
/// and calls it over HTTP. One application instance is shared by all tests in this class.
/// </summary>
public sealed class TodoApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_ReturnsHealthyWithVersion()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Healthy", json.RootElement.GetProperty("status").GetString());
        Assert.Equal("1.0.0", json.RootElement.GetProperty("version").GetString());
    }

    [Fact]
    public async Task Post_ThenGet_ReturnsTheCreatedItem()
    {
        var post = await _client.PostAsJsonAsync("/api/todos", new { title = "Write the report" });
        var created = await post.Content.ReadFromJsonAsync<TodoItem>();

        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        Assert.NotNull(created);
        Assert.Equal($"/api/todos/{created.Id}", post.Headers.Location?.ToString());

        var fetched = await _client.GetFromJsonAsync<TodoItem>($"/api/todos/{created.Id}");

        Assert.Equal(created, fetched);
    }

    [Fact]
    public async Task Post_WithEmptyTitle_ReturnsValidationProblem()
    {
        var response = await _client.PostAsJsonAsync("/api/todos", new { title = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Title is required.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Get_UnknownId_ReturnsNotFound()
    {
        var response = await _client.GetAsync("/api/todos/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_ExistingItem_ReturnsNoContentAndItIsGone()
    {
        var post = await _client.PostAsJsonAsync("/api/todos", new { title = "Temporary" });
        var created = await post.Content.ReadFromJsonAsync<TodoItem>();
        Assert.NotNull(created);

        var delete = await _client.DeleteAsync($"/api/todos/{created.Id}");
        var getAfterDelete = await _client.GetAsync($"/api/todos/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, getAfterDelete.StatusCode);
    }

    [Fact]
    public async Task Metrics_ExposesHttpAndBusinessMetrics()
    {
        await _client.PostAsJsonAsync("/api/todos", new { title = "Counted" });

        var metrics = await _client.GetStringAsync("/metrics");

        Assert.Contains("http_request_duration_seconds", metrics);
        Assert.Contains("http_requests_received_total", metrics);
        Assert.Contains("todo_items_created_total", metrics);
        Assert.Contains("app_info", metrics);
    }

    [Fact]
    public async Task Chaos_WithErrorRateOne_FailsApiRequestsButNotHealth()
    {
        using var chaosFactory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Chaos:ErrorRate"] = "1" })));
        using var client = chaosFactory.CreateClient();

        var api = await client.GetAsync("/api/todos");
        var health = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.InternalServerError, api.StatusCode);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }
}
