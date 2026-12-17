var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// Todo items live in memory for now, so they reset when the app restarts.
builder.Services.AddSingleton<TodoStore>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast =  Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast");

app.MapGet("/todos", (TodoStore store) => store.GetAll())
.WithName("GetTodos");

app.MapGet("/todos/{id:int}", (int id, TodoStore store) =>
    store.TryGet(id) is { } item ? Results.Ok(item) : Results.NotFound())
.WithName("GetTodo");

app.MapPost("/todos", (CreateTodoRequest request, TodoStore store) =>
{
    if (string.IsNullOrWhiteSpace(request.Title))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["title"] = ["A title is required."]
        });
    }

    var item = store.Add(request.Title.Trim());
    return Results.Created($"/todos/{item.Id}", item);
})
.WithName("CreateTodo");

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

record TodoItem(int Id, string Title, bool Done);

record CreateTodoRequest(string? Title);

// Keeps todo items in a list in memory. The lock makes it safe when
// several requests arrive at the same time.
class TodoStore
{
    private readonly List<TodoItem> _items = [];
    private readonly Lock _lock = new();
    private int _nextId = 1;

    public TodoItem[] GetAll()
    {
        lock (_lock)
        {
            return _items.ToArray();
        }
    }

    public TodoItem? TryGet(int id)
    {
        lock (_lock)
        {
            return _items.Find(item => item.Id == id);
        }
    }

    public TodoItem Add(string title)
    {
        lock (_lock)
        {
            var item = new TodoItem(_nextId++, title, Done: false);
            _items.Add(item);
            return item;
        }
    }
}
