using ZgloszeniaWspolnoty.Contracts;

namespace ZgloszeniaWspolnoty.Api.Weather;

// Holds the latest generated forecasts. Registered as a singleton: the background service
// writes, request handlers read. Each update swaps in a whole new array, so a reader always
// sees one complete set and no locking is needed.
public sealed class WeatherForecastStore
{
    // Filled at construction so requests arriving before the first refresh still get data.
    private WeatherForecast[] forecasts = WeatherForecastGenerator.Generate();

    public IReadOnlyList<WeatherForecast> Current => Volatile.Read(ref forecasts);

    public void Replace(WeatherForecast[] newForecasts) => Volatile.Write(ref forecasts, newForecasts);
}
