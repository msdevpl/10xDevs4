using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Application.Auth;

// Outcome of a sign-in or a refresh. A closed set: the private constructor allows only the
// nested cases, so a switch over them is exhaustive.
public abstract record AuthResult
{
    private AuthResult()
    {
    }

    public sealed record Success(AuthResponse Response) : AuthResult;

    // Unknown e-mail or wrong password; same response and similar timing on purpose. Lockout
    // (below) still confirms an existing account after 5 attempts: an accepted trade-off.
    public sealed record InvalidCredentials : AuthResult;

    // Too many failed sign-ins; the account is locked for a few minutes.
    public sealed record LockedOut : AuthResult;

    // The refresh token is unknown, expired or revoked.
    public sealed record InvalidToken : AuthResult;
}
