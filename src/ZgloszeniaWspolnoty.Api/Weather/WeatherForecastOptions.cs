using System.ComponentModel.DataAnnotations;

namespace ZgloszeniaWspolnoty.Api.Weather;

// Bound from the "WeatherForecast" configuration section (appsettings.json).
public sealed class WeatherForecastOptions
{
    public const string SectionName = "WeatherForecast";

    // How often WeatherForecastRefreshService replaces the forecasts with new random data.
    [Range(1, 3600)]
    public int RefreshIntervalSeconds { get; set; } = 5;
}
