using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ClaudeCodeTest.Tests;

// Each test creates its own WebApplicationFactory, so each one starts a
// fresh app with an empty in-memory todo list. That keeps tests from
// seeing items added by other tests.
public class TodoEndpointTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory = new();
    private readonly HttpClient _client;

    public TodoEndpointTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Get_WhenEmpty_ReturnsEmptyList()
    {
        var response = await _client.GetAsync("/todos");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var todos = await response.Content.ReadFromJsonAsync<TodoDto[]>();
        Assert.NotNull(todos);
        Assert.Empty(todos);
    }

    [Fact]
    public async Task Post_WithTitle_ReturnsCreatedItem()
    {
        var response = await _client.PostAsJsonAsync("/todos", new { title = "Buy milk" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<TodoDto>();
        Assert.NotNull(item);
        Assert.True(item.Id > 0);
        Assert.Equal("Buy milk", item.Title);
        Assert.False(item.Done);
        Assert.Equal($"/todos/{item.Id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Post_ThenGet_ReturnsAllItems()
    {
        await _client.PostAsJsonAsync("/todos", new { title = "First" });
        await _client.PostAsJsonAsync("/todos", new { title = "Second" });

        var todos = await _client.GetFromJsonAsync<TodoDto[]>("/todos");

        Assert.NotNull(todos);
        Assert.Equal(["First", "Second"], todos.Select(t => t.Title));
        Assert.Equal(2, todos.Select(t => t.Id).Distinct().Count());
        Assert.All(todos, t => Assert.False(t.Done));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Post_WithoutTitle_ReturnsBadRequest(string? title)
    {
        var response = await _client.PostAsJsonAsync("/todos", new { title });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var todos = await _client.GetFromJsonAsync<TodoDto[]>("/todos");
        Assert.NotNull(todos);
        Assert.Empty(todos);
    }

    [Fact]
    public async Task GetById_FollowingLocationHeader_ReturnsCreatedItem()
    {
        var postResponse = await _client.PostAsJsonAsync("/todos", new { title = "Walk dog" });
        var created = await postResponse.Content.ReadFromJsonAsync<TodoDto>();
        Assert.NotNull(postResponse.Headers.Location);

        var response = await _client.GetAsync(postResponse.Headers.Location);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<TodoDto>();
        Assert.Equal(created, item);
    }

    [Fact]
    public async Task GetById_UnknownId_ReturnsNotFound()
    {
        var response = await _client.GetAsync("/todos/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Patch_DoneOnly_MarksDoneAndKeepsTitle()
    {
        var created = await CreateTodoAsync("Buy milk");

        var response = await _client.PatchAsJsonAsync($"/todos/{created.Id}", new { done = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<TodoDto>();
        Assert.Equal(created with { Done = true }, item);
        Assert.Equal(item, await _client.GetFromJsonAsync<TodoDto>($"/todos/{created.Id}"));
    }

    [Fact]
    public async Task Patch_TitleOnly_ChangesTitleAndKeepsDone()
    {
        var created = await CreateTodoAsync("Buy milk");
        await _client.PatchAsJsonAsync($"/todos/{created.Id}", new { done = true });

        var response = await _client.PatchAsJsonAsync($"/todos/{created.Id}", new { title = "  Buy oat milk  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<TodoDto>();
        Assert.Equal(new TodoDto(created.Id, "Buy oat milk", Done: true), item);
    }

    [Fact]
    public async Task Patch_BlankTitle_ReturnsBadRequestAndLeavesItem()
    {
        var created = await CreateTodoAsync("Buy milk");

        var response = await _client.PatchAsJsonAsync($"/todos/{created.Id}", new { title = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(created, await _client.GetFromJsonAsync<TodoDto>($"/todos/{created.Id}"));
    }

    [Fact]
    public async Task Patch_EmptyBody_ReturnsBadRequestAndLeavesItem()
    {
        var created = await CreateTodoAsync("Buy milk");

        var response = await _client.PatchAsJsonAsync($"/todos/{created.Id}", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(created, await _client.GetFromJsonAsync<TodoDto>($"/todos/{created.Id}"));
    }

    [Fact]
    public async Task Patch_UnknownId_ReturnsNotFound()
    {
        var response = await _client.PatchAsJsonAsync("/todos/999", new { done = true });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_ExistingItem_RemovesIt()
    {
        var kept = await CreateTodoAsync("Keep me");
        var deleted = await CreateTodoAsync("Delete me");

        var response = await _client.DeleteAsync($"/todos/{deleted.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var getResponse = await _client.GetAsync($"/todos/{deleted.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
        Assert.Equal([kept], await _client.GetFromJsonAsync<TodoDto[]>("/todos"));
    }

    [Fact]
    public async Task Delete_UnknownId_ReturnsNotFound()
    {
        var response = await _client.DeleteAsync("/todos/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<TodoDto> CreateTodoAsync(string title)
    {
        var response = await _client.PostAsJsonAsync("/todos", new { title });
        response.EnsureSuccessStatusCode();
        var item = await response.Content.ReadFromJsonAsync<TodoDto>();
        Assert.NotNull(item);
        return item;
    }

    // The tests read the JSON into their own copy of the item's shape.
    private record TodoDto(int Id, string Title, bool Done);
}
