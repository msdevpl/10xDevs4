using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using ZgloszeniaWspolnoty.Contracts;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

public class WeatherHubTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task ConnectedClient_AfterRefreshInterval_ReceivesWeatherUpdate()
    {
        var app = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("WeatherForecast:RefreshIntervalSeconds", "1"));
        var server = app.Server;

        // TestServer has no real sockets, so connect through its in-memory handler with long polling.
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, WeatherHubContract.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
            })
            .Build();

        var received = new TaskCompletionSource<WeatherForecast[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<WeatherForecast[]>(nameof(IWeatherClient.WeatherUpdated), data => received.TrySetResult(data));

        await connection.StartAsync();

        var forecasts = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(10, forecasts.Length);
    }
}
