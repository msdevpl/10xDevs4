using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ZgloszeniaWspolnoty.Contracts.Auth;
using ZgloszeniaWspolnoty.Infrastructure.Identity;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

// Sign-in, refresh-token rotation, sign-out and endpoint protection, against the real database.
// The database is shared by the whole collection, so every test signs in with its own account.
[Collection("Api")]
public class AuthEndpointsTests(ApiFactory factory)
{
    private const string InvalidCredentialsTitle = "Nieprawidłowy e-mail lub hasło.";
    private const string LockedOutTitle = "Zbyt wiele nieudanych prób. Spróbuj ponownie za kilka minut.";
    private const string InvalidTokenTitle = "Sesja wygasła. Zaloguj się ponownie.";

    [Fact]
    public async Task Login_ValidCredentials_ReturnsTokensAndRole()
    {
        var user = await TestUsers.CreateAsync(factory, AppRoles.Manager);
        var client = factory.CreateClient();

        var response = await LoginAsync(client, user.Email, user.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrEmpty(auth.AccessToken));
        Assert.False(string.IsNullOrEmpty(auth.RefreshToken));
        Assert.True(auth.AccessTokenExpiresAt > DateTimeOffset.UtcNow);
        Assert.Equal(new CurrentUserDto(user.Email, user.DisplayName, AppRoles.Manager), auth.User);
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownEmail_ReturnTheSameUnauthorized()
    {
        var user = await TestUsers.CreateAsync(factory);
        var client = factory.CreateClient();

        var wrongPassword = await LoginAsync(client, user.Email, "Zle-Haslo-1");
        var unknownEmail = await LoginAsync(client, $"{Guid.NewGuid():N}@example.test", user.Password);

        await AssertUnauthorizedAsync(wrongPassword, InvalidCredentialsTitle);
        await AssertUnauthorizedAsync(unknownEmail, InvalidCredentialsTitle);
    }

    [Fact]
    public async Task Login_AfterFiveFailedAttempts_RejectsTheCorrectPasswordWithLockoutMessage()
    {
        var user = await TestUsers.CreateAsync(factory);
        var client = factory.CreateClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var failed = await LoginAsync(client, user.Email, "Zle-Haslo-1");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var response = await LoginAsync(client, user.Email, user.Password);

        await AssertUnauthorizedAsync(response, LockedOutTitle);
    }

    [Fact]
    public async Task Login_EmptyEmail_ReturnsBadRequest()
    {
        var client = factory.CreateClient();

        var response = await LoginAsync(client, "", TestUsers.Password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(nameof(LoginRequest.Email), problem.Errors.Keys);
    }

    [Fact]
    public async Task Me_WithoutToken_ReturnsUnauthorized()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync(AuthRoutes.Me);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithToken_ReturnsTheSignedInUser()
    {
        var user = await TestUsers.CreateAsync(factory, AppRoles.Staff);
        var client = factory.CreateClient();
        var auth = await LoginOkAsync(client, user);

        var response = await GetMeAsync(client, auth.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            new CurrentUserDto(user.Email, user.DisplayName, AppRoles.Staff),
            await response.Content.ReadFromJsonAsync<CurrentUserDto>());
    }

    [Fact]
    public async Task Me_WithTokenSignedWithAnotherKey_ReturnsUnauthorized()
    {
        var jwt = factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        var anotherKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("another-signing-key-of-an-attacker-0123456789"));
        var forged = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(anotherKey, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [AuthClaimTypes.Subject] = Guid.NewGuid().ToString(),
                [AuthClaimTypes.Email] = "intruz@example.test",
                [AuthClaimTypes.Name] = "Intruz",
                [AuthClaimTypes.Role] = AppRoles.Manager,
            },
        });
        var client = factory.CreateClient();

        var response = await GetMeAsync(client, forged);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_ValidToken_ReturnsNewPairAndRejectsTheOldToken()
    {
        var user = await TestUsers.CreateAsync(factory);
        var client = factory.CreateClient();
        var first = await LoginOkAsync(client, user);

        var refreshed = await RefreshAsync(client, first.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var second = await refreshed.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(second);
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.NotEqual(first.AccessToken, second.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await GetMeAsync(client, second.AccessToken)).StatusCode);

        await AssertUnauthorizedAsync(await RefreshAsync(client, first.RefreshToken), InvalidTokenTitle);
    }

    [Fact]
    public async Task Refresh_SameTokenTwiceAtOnce_OneWinsThenTheFamilyIsRevoked()
    {
        var user = await TestUsers.CreateAsync(factory);
        var client = factory.CreateClient();
        var first = await LoginOkAsync(client, user);

        // Two tabs or two requests racing with one token. Whichever loses (a concurrency conflict
        // on RevokedAt, or a token already revoked) counts as reuse and revokes the family.
        var responses = await Task.WhenAll(
            RefreshAsync(client, first.RefreshToken),
            RefreshAsync(client, first.RefreshToken));

        var winner = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var loser = Assert.Single(responses, r => r.StatusCode != HttpStatusCode.OK);
        await AssertUnauthorizedAsync(loser, InvalidTokenTitle);
        var second = await winner.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(second);
        await AssertUnauthorizedAsync(await RefreshAsync(client, second.RefreshToken), InvalidTokenTitle);
    }

    [Fact]
    public async Task Refresh_ReusedOldToken_AlsoRevokesTheNewToken()
    {
        var user = await TestUsers.CreateAsync(factory);
        var client = factory.CreateClient();
        var first = await LoginOkAsync(client, user);
        var second = await RefreshOkAsync(client, first.RefreshToken);

        var reuse = await RefreshAsync(client, first.RefreshToken);

        await AssertUnauthorizedAsync(reuse, InvalidTokenTitle);
        await AssertUnauthorizedAsync(await RefreshAsync(client, second.RefreshToken), InvalidTokenTitle);
    }

    [Fact]
    public async Task Refresh_TwelveHoursAfterSignIn_IsRejectedEvenAfterRotation()
    {
        var user = await TestUsers.CreateAsync(factory);
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var client = factory
            .WithWebHostBuilder(b => b.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)))
            .CreateClient();
        var first = await LoginOkAsync(client, user);

        // Shortly before the session's end: rotation still works, but the new token keeps the
        // family's expiry, 12 hours after sign-in, instead of 12 hours from its own issue.
        clock.Advance(TimeSpan.FromHours(12) - TimeSpan.FromMinutes(1));
        var second = await RefreshOkAsync(client, first.RefreshToken);

        clock.Advance(TimeSpan.FromMinutes(1) + TimeSpan.FromSeconds(1));
        var response = await RefreshAsync(client, second.RefreshToken);

        await AssertUnauthorizedAsync(response, InvalidTokenTitle);
    }

    [Fact]
    public async Task Logout_RevokesTheRefreshToken()
    {
        var user = await TestUsers.CreateAsync(factory);
        var client = factory.CreateClient();
        var auth = await LoginOkAsync(client, user);

        var logout = await client.PostAsJsonAsync(AuthRoutes.Logout, new RefreshRequest(auth.RefreshToken));

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        await AssertUnauthorizedAsync(await RefreshAsync(client, auth.RefreshToken), InvalidTokenTitle);
    }

    [Fact]
    public async Task Logout_UnknownToken_ReturnsNoContent()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(AuthRoutes.Logout, new RefreshRequest("unknown-token"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Health_WithoutToken_ReturnsHealthy()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync(AuthRoutes.Login, new LoginRequest { Email = email, Password = password });

    private static async Task<AuthResponse> LoginOkAsync(HttpClient client, TestUser user)
    {
        var response = await LoginAsync(client, user.Email, user.Password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        return auth;
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken) =>
        client.PostAsJsonAsync(AuthRoutes.Refresh, new RefreshRequest(refreshToken));

    private static async Task<AuthResponse> RefreshOkAsync(HttpClient client, string refreshToken)
    {
        var response = await RefreshAsync(client, refreshToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        return auth;
    }

    private static async Task<HttpResponseMessage> GetMeAsync(HttpClient client, string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, AuthRoutes.Me);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await client.SendAsync(request);
    }

    private static async Task AssertUnauthorizedAsync(HttpResponseMessage response, string expectedTitle)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(expectedTitle, problem.Title);
    }
}
