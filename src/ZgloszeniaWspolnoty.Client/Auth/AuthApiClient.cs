using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ZgloszeniaWspolnoty.Client.Services;
using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Client.Auth;

/// <summary>
/// Calls the anonymous sign-in endpoints of the API. Uses the client without
/// <see cref="BearerTokenHandler"/>: the handler itself refreshes through this class, so going
/// through it here would recurse.
/// </summary>
public sealed class AuthApiClient(IHttpClientFactory httpClientFactory)
{
    private const string GenericLoginError = "Nie udało się zalogować. Spróbuj ponownie.";
    private const string ConnectionError = "Nie udało się połączyć z serwerem. Spróbuj ponownie za chwilę.";

    /// <summary>Signs in. Never throws for HTTP or network errors: they come back as a message to show.</summary>
    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await CreateClient().PostAsJsonAsync(AuthRoutes.Login, request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var session = await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken);
                return session is null ? LoginResult.Failed(GenericLoginError) : LoginResult.Succeeded(session);
            }

            // 401 and 429 carry a Polish message for the user in the ProblemDetails title
            // (wrong credentials, locked out, too many attempts). Anything else gets a generic message.
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.TooManyRequests)
            {
                return LoginResult.Failed(await ReadProblemTitleAsync(response, cancellationToken) ?? GenericLoginError);
            }

            return LoginResult.Failed(GenericLoginError);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
            || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // Unreachable API, HttpClient timeout (e.g. a hanging cold start), or a response that
            // isn't the API's JSON (e.g. a wrong ApiBaseAddress answered by the static host).
            return LoginResult.Failed(ConnectionError);
        }
    }

    /// <returns>
    /// A new token pair, or <c>null</c> when the API rejects the refresh token (expired, revoked or reused).
    /// </returns>
    /// <exception cref="HttpRequestException">
    /// The API is unreachable, failed, timed out or answered something other than its JSON;
    /// the session may still be valid.
    /// </exception>
    public async Task<AuthResponse?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await CreateClient().PostAsJsonAsync(
                AuthRoutes.Refresh, new RefreshRequest(refreshToken), cancellationToken);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException("The token refresh timed out.", ex);
        }
        catch (JsonException ex)
        {
            throw new HttpRequestException("The token refresh returned an invalid response.", ex);
        }
    }

    /// <summary>Revokes the refresh token (and its family). The API always answers 204.</summary>
    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken)
    {
        using var response = await CreateClient().PostAsJsonAsync(
            AuthRoutes.Logout, new RefreshRequest(refreshToken), cancellationToken);
    }

    private HttpClient CreateClient() => httpClientFactory.CreateClient(ApiHttpClients.Anonymous);

    private static async Task<string?> ReadProblemTitleAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemTitle>(cancellationToken);
            return string.IsNullOrWhiteSpace(problem?.Title) ? null : problem.Title;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    // The only ProblemDetails field the client needs; the client doesn't reference ASP.NET Core MVC.
    private sealed record ProblemTitle(string? Title);
}

/// <summary>The outcome of a sign-in: the new session, or a message for the user.</summary>
public sealed record LoginResult(AuthResponse? Session, string? Error)
{
    public static LoginResult Succeeded(AuthResponse session) => new(session, null);

    public static LoginResult Failed(string error) => new(null, error);
}
