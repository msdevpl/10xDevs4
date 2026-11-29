namespace ZgloszeniaWspolnoty.Contracts;

// SignalR contract for the weather hub: methods the API calls on connected clients.
// Shared by both sides, so the method name and payload cannot drift.
public interface IWeatherClient
{
    Task WeatherUpdated(WeatherForecast[] forecasts);
}

public static class WeatherHubContract
{
    // Relative to the API base address.
    public const string Path = "hubs/weather";
}
