using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Infrastructure.Identity;

// The single place that issues a token pair (access JWT + refresh token), whatever the way of
// signing in: password today, a future external provider through the same call.
public interface ITokenService
{
    // Issues an access token and a refresh token in the given family and saves the refresh token
    // (hash only). The save also commits any change already pending in the scoped AppDbContext,
    // which rotation relies on: revoking the old token and storing the new one is one SaveChanges.
    // A new family's refresh token is valid RefreshTokenHours; a rotation passes the family's
    // expiry, so rotating never extends a session past RefreshTokenHours from sign-in.
    Task<AuthResponse> IssueAsync(
        AppUser user, Guid familyId, CancellationToken cancellationToken, DateTimeOffset? refreshTokenExpiresAt = null);
}
