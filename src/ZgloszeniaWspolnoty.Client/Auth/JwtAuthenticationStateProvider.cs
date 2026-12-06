using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Client.Auth;

/// <summary>
/// Builds the signed-in user for AuthorizeView and [Authorize] from the session's
/// <see cref="CurrentUserDto"/>, and notifies on sign-in and sign-out. The client never parses the
/// JWT itself: the API checks the token, the client only shows the matching screens.
/// </summary>
public sealed class JwtAuthenticationStateProvider : AuthenticationStateProvider, IDisposable
{
    private const string AuthenticationType = "jwt";

    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));

    private readonly AuthSession session;

    public JwtAuthenticationStateProvider(AuthSession session)
    {
        this.session = session;
        session.UserChanged += OnUserChanged;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync() =>
        ToState(await session.GetUserAsync());

    public void Dispose() => session.UserChanged -= OnUserChanged;

    private void OnUserChanged(CurrentUserDto? user) =>
        NotifyAuthenticationStateChanged(Task.FromResult(ToState(user)));

    private static AuthenticationState ToState(CurrentUserDto? user)
    {
        if (user is null)
        {
            return Anonymous;
        }

        Claim[] claims =
        [
            new(AuthClaimTypes.Name, user.DisplayName),
            new(AuthClaimTypes.Email, user.Email),
            new(AuthClaimTypes.Role, user.Role),
        ];

        var identity = new ClaimsIdentity(claims, AuthenticationType, AuthClaimTypes.Name, AuthClaimTypes.Role);
        return new AuthenticationState(new ClaimsPrincipal(identity));
    }
}
