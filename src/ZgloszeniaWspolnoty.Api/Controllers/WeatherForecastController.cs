using Microsoft.AspNetCore.Mvc;
using ZgloszeniaWspolnoty.Api.Weather;
using ZgloszeniaWspolnoty.Contracts;

namespace ZgloszeniaWspolnoty.Api.Controllers;

[ApiController]
[Route("[controller]")]
public class WeatherForecastController(WeatherForecastStore store) : ControllerBase
{
    // Returns the latest snapshot; WeatherForecastRefreshService replaces it every few seconds.
    [HttpGet(Name = "GetWeatherForecast")]
    public IReadOnlyList<WeatherForecast> Get() => store.Current;
}
