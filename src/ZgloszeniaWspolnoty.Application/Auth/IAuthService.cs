using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Application.Auth;

// Sign-in with e-mail and password, refresh-token rotation and sign-out.
public interface IAuthService
{
    // InvalidCredentials for an unknown e-mail and for a wrong password alike; LockedOut after
    // too many failed attempts; otherwise Success with a token pair that starts a new family.
    Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    // Rotates the refresh token: Success with a new pair in the same family, or InvalidToken.
    // Presenting an already revoked token revokes its whole family (reuse detection).
    Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    // Revokes the family of the given refresh token. An unknown token is not an error.
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken);
}
