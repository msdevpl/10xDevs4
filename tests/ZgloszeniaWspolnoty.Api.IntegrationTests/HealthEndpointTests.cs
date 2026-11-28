using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

// WebApplicationFactory runs the real API in memory (Development environment by default).
public class HealthEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_WhenApiIsRunning_ReturnsHealthy()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_FromAllowedClientOrigin_ReturnsCorsHeader()
    {
        // The Blazor client calls /health cross-origin, so without this header the browser
        // would block the response and the client would wrongly report the API as down.
        var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", "http://localhost:5127");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "http://localhost:5127",
            Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }
}
