using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

// The per-IP limit on sign-in attempts. Each test host gets a low limit and its own limiter
// state; the client IP comes from X-Forwarded-For, as behind the Container Apps ingress.
[Collection("Api")]
public class LoginRateLimitTests(ApiFactory factory)
{
    private const int PermitLimit = 3;

    private HttpClient CreateClient() =>
        factory
            .WithWebHostBuilder(b => b.UseSetting(LoginRateLimit.PermitLimitKey, PermitLimit.ToString()))
            .CreateClient();

    [Fact]
    public async Task Login_OverTheLimitFromOneIp_ReturnsTooManyRequests()
    {
        var client = CreateClient();

        for (var attempt = 0; attempt < PermitLimit; attempt++)
        {
            var allowed = await LoginFromAsync(client, "203.0.113.20");
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        var rejected = await LoginFromAsync(client, "203.0.113.20");

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        var problem = await rejected.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Zbyt wiele prób logowania. Spróbuj ponownie za minutę.", problem?.Title);
    }

    [Fact]
    public async Task Login_LimitIsPerIp_OtherIpStillGetsThrough()
    {
        var client = CreateClient();
        for (var attempt = 0; attempt <= PermitLimit; attempt++)
        {
            await LoginFromAsync(client, "203.0.113.30");
        }

        var otherIp = await LoginFromAsync(client, "203.0.113.31");

        Assert.Equal(HttpStatusCode.Unauthorized, otherIp.StatusCode);
    }

    // An unknown e-mail: no account needed, the API answers 401 until the limit kicks in.
    private static async Task<HttpResponseMessage> LoginFromAsync(HttpClient client, string ip)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/" + AuthRoutes.Login)
        {
            Content = JsonContent.Create(new LoginRequest
            {
                Email = $"{Guid.NewGuid():N}@example.test",
                Password = "Zle-Haslo-1",
            }),
        };
        request.Headers.Add("X-Forwarded-For", ip);
        return await client.SendAsync(request);
    }
}
