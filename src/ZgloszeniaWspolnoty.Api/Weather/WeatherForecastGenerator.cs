using ZgloszeniaWspolnoty.Contracts;

namespace ZgloszeniaWspolnoty.Api.Weather;

// Produces a set of random sample forecasts for the next days.
public static class WeatherForecastGenerator
{
    private const int Days = 10;

    private static readonly string[] Summaries =
    [
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    ];

    public static WeatherForecast[] Generate()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);

        return Enumerable.Range(1, Days).Select(day => new WeatherForecast
        {
            Date = today.AddDays(day),
            TemperatureC = Random.Shared.Next(-20, 55),
            Summary = Summaries[Random.Shared.Next(Summaries.Length)]
        })
        .ToArray();
    }
}
