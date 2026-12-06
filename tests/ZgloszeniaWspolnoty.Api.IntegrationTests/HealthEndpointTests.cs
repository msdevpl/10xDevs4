using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

// /health is the readiness probe: it reports Healthy only when the database is reachable.
[Collection("Api")]
public class HealthEndpointTests(ApiFactory factory)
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

    [Fact]
    public async Task Health_WhenDatabaseIsUnreachable_ReturnsServiceUnavailable()
    {
        // Nothing listens on port 1, so the connection is refused at once. EF doesn't retry
        // that error, so this test does not exercise the check timeout.
        var client = CreateClient(
            "Server=127.0.0.1,1;Database=x;User Id=sa;Password=x;Connect Timeout=1;TrustServerCertificate=True");

        var stopwatch = Stopwatch.StartNew();
        var response = await client.GetAsync("/health");
        stopwatch.Stop();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(15), $"/health took {stopwatch.Elapsed}.");
    }

    [Fact]
    public async Task Health_WhenDatabaseLoginFails_ReturnsServiceUnavailableWithinTimeout()
    {
        // A login failure (error 18456) is retried by EF for up to a minute, so only the
        // 8 s timeout on the "database" check keeps /health this fast.
        var wrongPassword = new SqlConnectionStringBuilder(factory.ConnectionString)
        {
            Password = "Wrong-password-1",
        }.ConnectionString;
        var client = CreateClient(wrongPassword);

        var stopwatch = Stopwatch.StartNew();
        var response = await client.GetAsync("/health");
        stopwatch.Stop();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(12), $"/health took {stopwatch.Elapsed}.");
    }

    private HttpClient CreateClient(string connectionString) =>
        factory
            .WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Default", connectionString))
            .CreateClient();
}
