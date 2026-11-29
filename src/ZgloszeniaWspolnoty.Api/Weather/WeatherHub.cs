using Microsoft.AspNetCore.SignalR;
using ZgloszeniaWspolnoty.Contracts;

namespace ZgloszeniaWspolnoty.Api.Weather;

// Push channel for weather updates. Clients only listen; the server broadcasts
// through IHubContext from WeatherForecastRefreshService, so the hub has no methods.
public sealed class WeatherHub : Hub<IWeatherClient>;
