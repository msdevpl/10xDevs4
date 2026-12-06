using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ZgloszeniaWspolnoty.Contracts.Auth;
using ZgloszeniaWspolnoty.Infrastructure.Persistence;

namespace ZgloszeniaWspolnoty.Infrastructure.Identity;

// Access token: an HS256 JWT with sub, email, name, role and jti, valid AccessTokenMinutes.
// Refresh token: 32 random bytes (base64url), valid RefreshTokenHours from sign-in (rotations
// inherit the family's expiry); the database stores only its SHA-256 hash.
public sealed class TokenService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    IOptions<JwtOptions> options,
    TimeProvider timeProvider) : ITokenService
{
    private static readonly JsonWebTokenHandler TokenHandler = new();

    public async Task<AuthResponse> IssueAsync(
        AppUser user, Guid familyId, CancellationToken cancellationToken, DateTimeOffset? refreshTokenExpiresAt = null)
    {
        var jwt = options.Value;
        var now = timeProvider.GetUtcNow();
        var role = await GetSingleRoleAsync(user);
        var email = user.Email ?? string.Empty;

        var accessTokenExpiresAt = now.AddMinutes(jwt.AccessTokenMinutes);
        var accessToken = TokenHandler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = accessTokenExpiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(jwt.CreateSigningKey(), SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [AuthClaimTypes.Subject] = user.Id.ToString(),
                [AuthClaimTypes.Email] = email,
                [AuthClaimTypes.Name] = user.DisplayName,
                [AuthClaimTypes.Role] = role,
                [AuthClaimTypes.TokenId] = Guid.NewGuid().ToString(),
            },
        });

        var refreshToken = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            FamilyId = familyId,
            TokenHash = HashRefreshToken(refreshToken),
            CreatedAt = now,
            ExpiresAt = refreshTokenExpiresAt ?? now.AddHours(jwt.RefreshTokenHours),
        });
        await db.SaveChangesAsync(cancellationToken);

        return new AuthResponse(
            accessToken,
            accessTokenExpiresAt,
            refreshToken,
            new CurrentUserDto(email, user.DisplayName, role));
    }

    // SHA-256 of the token as 64 lowercase hex characters (RefreshToken.TokenHash).
    internal static string HashRefreshToken(string refreshToken) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));

    // Every account has exactly one role (AccountSeeder and, later, account management ensure it).
    private async Task<string> GetSingleRoleAsync(AppUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return roles.Count == 1
            ? roles[0]
            : throw new InvalidOperationException($"Account {user.Id} must have exactly one role but has {roles.Count}.");
    }
}
