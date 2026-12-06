using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ZgloszeniaWspolnoty.Application.Auth;
using ZgloszeniaWspolnoty.Contracts.Auth;
using ZgloszeniaWspolnoty.Infrastructure.Persistence;

namespace ZgloszeniaWspolnoty.Infrastructure.Identity;

// Sign-in with e-mail and password (no cookies: CheckPasswordSignInAsync only checks the password
// and the lockout), refresh-token rotation with reuse detection, and sign-out. Refresh tokens
// rotated from one sign-in form a family; presenting a revoked token revokes the whole family,
// because it means two parties hold the same token.
public sealed class AuthService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    IPasswordHasher<AppUser> passwordHasher,
    ITokenService tokenService,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    // Hash of a random password, made once per process. An unknown e-mail is checked against it,
    // so it costs the same PBKDF2 work as a known one and response time doesn't reveal accounts.
    private static string? dummyPasswordHash;

    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            var dummyUser = new AppUser();
            dummyPasswordHash ??= passwordHasher.HashPassword(dummyUser, Guid.NewGuid().ToString("N"));
            passwordHasher.VerifyHashedPassword(dummyUser, dummyPasswordHash, request.Password);
            return new AuthResult.InvalidCredentials();
        }

        var signIn = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (signIn.IsLockedOut)
        {
            return new AuthResult.LockedOut();
        }

        if (!signIn.Succeeded)
        {
            return new AuthResult.InvalidCredentials();
        }

        return new AuthResult.Success(await tokenService.IssueAsync(user, Guid.NewGuid(), cancellationToken));
    }

    public async Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var hash = TokenService.HashRefreshToken(refreshToken);
        var token = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null)
        {
            return new AuthResult.InvalidToken();
        }

        // Checked before expiry: replaying an old, already rotated token is reuse even after it
        // has expired, and the newer tokens of its family may still be valid.
        if (token.RevokedAt is not null)
        {
            await RevokeFamilyOnReuseAsync(token.FamilyId, cancellationToken);
            return new AuthResult.InvalidToken();
        }

        var now = timeProvider.GetUtcNow();
        if (token.ExpiresAt <= now)
        {
            return new AuthResult.InvalidToken();
        }

        // A lockout (failed sign-ins) deliberately doesn't end an active session: anyone who
        // knows the e-mail can trigger it. Blocking an account by staff is checked from S-12 on.
        var user = await userManager.FindByIdAsync(token.UserId.ToString());
        if (user is null)
        {
            return new AuthResult.InvalidToken();
        }

        // Revoke the old token and store the new one in one SaveChanges (inside IssueAsync).
        // RevokedAt is a concurrency token, so if another request has rotated this token first,
        // the UPDATE matches no row and nothing is saved. The new token keeps the family's expiry:
        // a session ends RefreshTokenHours after sign-in, however often it refreshes.
        token.RevokedAt = now;
        try
        {
            return new AuthResult.Success(
                await tokenService.IssueAsync(user, token.FamilyId, cancellationToken, token.ExpiresAt));
        }
        catch (DbUpdateConcurrencyException)
        {
            // Two requests presented the same token: treat it as reuse.
            db.ChangeTracker.Clear();
            await RevokeFamilyOnReuseAsync(token.FamilyId, cancellationToken);
            return new AuthResult.InvalidToken();
        }
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var hash = TokenService.HashRefreshToken(refreshToken);
        var familyId = await db.RefreshTokens
            .Where(t => t.TokenHash == hash)
            .Select(t => (Guid?)t.FamilyId)
            .SingleOrDefaultAsync(cancellationToken);
        if (familyId is null)
        {
            return;
        }

        await RevokeFamilyAsync(familyId.Value, cancellationToken);
    }

    private async Task RevokeFamilyOnReuseAsync(Guid familyId, CancellationToken cancellationToken)
    {
        logger.LogWarning("Refresh token reuse detected; token family {FamilyId} revoked.", familyId);
        await RevokeFamilyAsync(familyId, cancellationToken);
    }

    // One UPDATE for every token of the family that is still active.
    private Task<int> RevokeFamilyAsync(Guid familyId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }
}
