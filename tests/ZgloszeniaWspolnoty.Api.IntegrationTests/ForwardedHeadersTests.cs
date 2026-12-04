using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

// In Azure Container Apps the ingress terminates TLS and forwards plain HTTP with
// X-Forwarded-Proto: https. The API must honour that header, otherwise UseHttpsRedirection
// would answer every request with a redirect.
public class ForwardedHeadersTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    // With a known HTTPS port, UseHttpsRedirection redirects plain HTTP requests
    // (without it, the redirect is skipped and these tests would prove nothing).
    private HttpClient CreateClient() =>
        factory
            .WithWebHostBuilder(b => b.UseSetting("https_port", "443"))
            .CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task Health_PlainHttpWithoutForwardedProto_IsRedirected()
    {
        var client = CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
    }

    [Fact]
    public async Task Health_BehindTlsTerminatingProxy_ReturnsHealthy()
    {
        var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-For", "203.0.113.10");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
