using System.Buffers.Text;
using System.Text.Json;
using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Client.Auth;

/// <summary>
/// The client's single source of the session: sign-in, sign-out and token refresh.
/// </summary>
/// <remarks>
/// Registered as a singleton: IHttpClientFactory builds <see cref="BearerTokenHandler"/> in its own
/// DI scope, so a scoped session would be a different instance there than in the
/// AuthenticationStateProvider. Refreshing is serialized: the API rotates refresh tokens and treats
/// a reused one as theft (it revokes the whole family), so two parallel refreshes with the same
/// token would sign the user out.
/// </remarks>
public sealed class AuthSession(SessionStore store, AuthApiClient authApi, TimeProvider timeProvider) : IDisposable
{
    /// <summary>The access token is refreshed this long before it expires, so it doesn't expire in flight.</summary>
    public static readonly TimeSpan RefreshBeforeExpiry = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan LogoutTimeout = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim refreshLock = new(1, 1);

    private AuthResponse? current;
    private bool loaded;

    /// <summary>Raised after sign-in, sign-out or a failed refresh, with the new user (<c>null</c> = signed out).</summary>
    public event Action<CurrentUserDto?>? UserChanged;

    public async Task<CurrentUserDto?> GetUserAsync() => (await LoadAsync())?.User;

    /// <returns><c>null</c> on success, otherwise a message for the user.</returns>
    public async Task<string?> SignInAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await authApi.LoginAsync(request, cancellationToken);
        if (result.Session is null)
        {
            return result.Error;
        }

        await refreshLock.WaitAsync(cancellationToken);
        try
        {
            await SetAsync(result.Session);
        }
        finally
        {
            refreshLock.Release();
        }

        return null;
    }

    /// <summary>
    /// Revokes the refresh token in the API and clears the session. A network error doesn't block
    /// signing out: the session is cleared locally anyway.
    /// </summary>
    public async Task SignOutAsync()
    {
        // Under the refresh lock, so a refresh in flight can't bring the session back afterwards.
        await refreshLock.WaitAsync();
        try
        {
            var session = await LoadAsync();
            if (session is not null)
            {
                using var timeout = new CancellationTokenSource(LogoutTimeout);
                try
                {
                    await authApi.LogoutAsync(session.RefreshToken, timeout.Token);
                }
                catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
                {
                    // The API is unreachable; the refresh token simply expires on its own.
                }
            }

            await ClearAsync();
        }
        finally
        {
            refreshLock.Release();
        }
    }

    /// <summary>
    /// The access token to send, refreshed first when it expires within <see cref="RefreshBeforeExpiry"/>.
    /// </summary>
    /// <returns><c>null</c> when signed out or when the refresh was rejected (the session is then cleared).</returns>
    /// <exception cref="HttpRequestException">The refresh could not reach the API; the session is kept.</exception>
    public async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        var session = await LoadAsync();
        if (session is null)
        {
            return null;
        }

        return IsExpiring(session) ? await RefreshAsync(session.AccessToken, cancellationToken) : session.AccessToken;
    }

    /// <summary>
    /// Replaces <paramref name="staleAccessToken"/> with a fresh one. Only one refresh runs at a time;
    /// a caller that waited for another caller's refresh gets that refresh's token instead of sending
    /// the (by then revoked) refresh token again.
    /// </summary>
    /// <returns><c>null</c> when signed out or when the refresh was rejected (the session is then cleared).</returns>
    /// <exception cref="HttpRequestException">The refresh could not reach the API; the session is kept.</exception>
    public async Task<string?> RefreshAsync(string staleAccessToken, CancellationToken cancellationToken)
    {
        await refreshLock.WaitAsync(cancellationToken);
        try
        {
            var session = await LoadAsync();
            if (session is null)
            {
                return null;
            }

            if (session.AccessToken != staleAccessToken && !IsExpiring(session))
            {
                return session.AccessToken;
            }

            // Not cancellable: once the API has rotated the token, the client must store the new
            // pair. Abandoning the call would leave only the revoked token, whose next use counts as
            // reuse and signs the user out.
            var refreshed = await authApi.RefreshAsync(session.RefreshToken, CancellationToken.None);
            if (refreshed is null)
            {
                await ClearAsync();
                return null;
            }

            await SetAsync(refreshed);
            return refreshed.AccessToken;
        }
        finally
        {
            refreshLock.Release();
        }
    }

    public void Dispose() => refreshLock.Dispose();

    private bool IsExpiring(AuthResponse session) =>
        session.AccessTokenExpiresAt - RefreshBeforeExpiry <= timeProvider.GetUtcNow();

    private async Task<AuthResponse?> LoadAsync()
    {
        if (!loaded)
        {
            current = await store.LoadAsync();
            loaded = true;
        }

        return current;
    }

    private async Task SetAsync(AuthResponse session)
    {
        // Keep the expiry on this device's clock: comparing the server's absolute time with a
        // device clock that runs fast would refresh before every request.
        if (ReadLifetime(session.AccessToken) is { } lifetime)
        {
            session = session with { AccessTokenExpiresAt = timeProvider.GetUtcNow() + lifetime };
        }

        current = session;
        loaded = true;
        await store.SaveAsync(session);
        UserChanged?.Invoke(session.User);
    }

    // The access token's lifetime (exp - iat in its payload), or null when it can't be read.
    private static TimeSpan? ReadLifetime(string accessToken)
    {
        var parts = accessToken.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        try
        {
            using var payload = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
            var root = payload.RootElement;
            return root.TryGetProperty("iat", out var iat) && iat.TryGetInt64(out var issuedAt)
                && root.TryGetProperty("exp", out var exp) && exp.TryGetInt64(out var expiresAt)
                && expiresAt > issuedAt
                    ? TimeSpan.FromSeconds(expiresAt - issuedAt)
                    : null;
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return null;
        }
    }

    private async Task ClearAsync()
    {
        current = null;
        loaded = true;
        await store.ClearAsync();
        UserChanged?.Invoke(null);
    }
}
