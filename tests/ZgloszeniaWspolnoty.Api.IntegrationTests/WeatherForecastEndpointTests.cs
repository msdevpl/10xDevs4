using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using ZgloszeniaWspolnoty.Contracts;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

public class WeatherForecastEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Get_BetweenRefreshes_ReturnsSameSnapshot()
    {
        // Interval far longer than the test, so no refresh can happen between the two calls.
        var client = CreateClient(refreshIntervalSeconds: 3600);

        var first = await GetTemperaturesAsync(client);
        var second = await GetTemperaturesAsync(client);

        Assert.Equal(10, first.Length);
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Get_AfterRefreshInterval_ReturnsNewData()
    {
        var client = CreateClient(refreshIntervalSeconds: 1);
        var initial = await GetTemperaturesAsync(client);

        // Poll rather than sleep a fixed time: the first refresh lands ~1 s after startup.
        var deadline = DateTime.UtcNow.AddSeconds(10);
        int[] current;
        do
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250));
            current = await GetTemperaturesAsync(client);
        }
        while (current.SequenceEqual(initial) && DateTime.UtcNow < deadline);

        Assert.NotEqual(initial, current);
    }

    private HttpClient CreateClient(int refreshIntervalSeconds) =>
        factory
            .WithWebHostBuilder(builder => builder.UseSetting(
                "WeatherForecast:RefreshIntervalSeconds", refreshIntervalSeconds.ToString()))
            .CreateClient();

    private static async Task<int[]> GetTemperaturesAsync(HttpClient client)
    {
        var forecasts = await client.GetFromJsonAsync<WeatherForecast[]>("/weatherforecast");
        Assert.NotNull(forecasts);
        return forecasts.Select(f => f.TemperatureC).ToArray();
    }
}
