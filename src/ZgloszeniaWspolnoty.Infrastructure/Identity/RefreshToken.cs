namespace ZgloszeniaWspolnoty.Infrastructure.Identity;

// A refresh token issued at sign-in or rotation. Only the SHA-256 hash of the token is stored,
// never the token itself. Tokens rotated from the same sign-in share a FamilyId.
public sealed class RefreshToken
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid FamilyId { get; set; }

    // SHA-256 of the token as 64 hex characters; unique.
    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    // A concurrency token: of two simultaneous refreshes with the same token, only one can
    // revoke (rotate) it; the other fails with DbUpdateConcurrencyException.
    public DateTimeOffset? RevokedAt { get; set; }
}
