using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using ZgloszeniaWspolnoty.Contracts;

namespace ZgloszeniaWspolnoty.Api.Weather;

// Background task hosted inside the API process: every WeatherForecast:RefreshIntervalSeconds
// (5 s by default) it replaces the stored forecasts with freshly generated data and pushes
// them to all clients connected to WeatherHub. It starts and stops together with the API.
public sealed class WeatherForecastRefreshService(
    WeatherForecastStore store,
    IHubContext<WeatherHub, IWeatherClient> hubContext,
    IOptions<WeatherForecastOptions> options,
    ILogger<WeatherForecastRefreshService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(options.Value.RefreshIntervalSeconds);
        using var timer = new PeriodicTimer(interval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var forecasts = WeatherForecastGenerator.Generate();
                store.Replace(forecasts);
                logger.LogDebug("Weather forecasts regenerated; next refresh in {Interval}", interval);

                await BroadcastAsync(forecasts);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The API is shutting down.
        }
    }

    // A failed push must not stop the refresh loop: the data is already stored,
    // and clients still get it on their next GET /weatherforecast.
    private async Task BroadcastAsync(WeatherForecast[] forecasts)
    {
        try
        {
            await hubContext.Clients.All.WeatherUpdated(forecasts);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to push weather update to SignalR clients");
        }
    }
}
