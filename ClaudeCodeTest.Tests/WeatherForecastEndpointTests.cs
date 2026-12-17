using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ClaudeCodeTest.Tests;

// These are integration tests: WebApplicationFactory starts the real app
// in memory (no network port), and each test sends HTTP requests to it.
// IClassFixture shares one running app across all tests in this class.
public class WeatherForecastEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] ExpectedSummaries =
    [
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    ];

    private readonly HttpClient _client;

    public WeatherForecastEndpointTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Get_ReturnsSuccessAndJson()
    {
        var response = await _client.GetAsync("/weatherforecast");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Get_ReturnsFiveForecasts()
    {
        var forecasts = await GetForecastsAsync();

        Assert.Equal(5, forecasts.Length);
    }

    [Fact]
    public async Task Get_ReturnsConsecutiveDatesStartingTomorrow()
    {
        var todayBefore = DateOnly.FromDateTime(DateTime.Now);
        var forecasts = await GetForecastsAsync();
        var todayAfter = DateOnly.FromDateTime(DateTime.Now);

        // Allow for the test running across midnight.
        Assert.InRange(forecasts[0].Date, todayBefore.AddDays(1), todayAfter.AddDays(1));
        for (var i = 1; i < forecasts.Length; i++)
        {
            Assert.Equal(forecasts[i - 1].Date.AddDays(1), forecasts[i].Date);
        }
    }

    [Fact]
    public async Task Get_ReturnsTemperaturesInExpectedRange()
    {
        var forecasts = await GetForecastsAsync();

        // The endpoint uses Random.Shared.Next(-20, 55): -20 inclusive, 55 exclusive.
        Assert.All(forecasts, f => Assert.InRange(f.TemperatureC, -20, 54));
    }

    [Fact]
    public async Task Get_ReturnsFahrenheitMatchingCelsius()
    {
        var forecasts = await GetForecastsAsync();

        Assert.All(forecasts, f =>
            Assert.Equal(32 + (int)(f.TemperatureC / 0.5556), f.TemperatureF));
    }

    [Fact]
    public async Task Get_ReturnsOnlyKnownSummaries()
    {
        var forecasts = await GetForecastsAsync();

        Assert.All(forecasts, f => Assert.Contains(f.Summary, ExpectedSummaries));
    }

    [Fact]
    public async Task Get_UnknownRoute_ReturnsNotFound()
    {
        var response = await _client.GetAsync("/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<ForecastDto[]> GetForecastsAsync()
    {
        var forecasts = await _client.GetFromJsonAsync<ForecastDto[]>("/weatherforecast");
        Assert.NotNull(forecasts);
        return forecasts;
    }

    // The app's WeatherForecast record isn't public, so the tests read the
    // JSON into their own copy of its shape.
    private record ForecastDto(DateOnly Date, int TemperatureC, int TemperatureF, string? Summary);
}
