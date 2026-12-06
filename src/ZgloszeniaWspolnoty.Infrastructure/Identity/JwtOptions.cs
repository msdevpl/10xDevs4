using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace ZgloszeniaWspolnoty.Infrastructure.Identity;

// Bound from the "Jwt" configuration section and validated at startup (ValidateOnStart), so the
// API refuses to start without a signing key. Issuer and Audience live in appsettings.json;
// SigningKey only in user-secrets locally and in a Container Apps secret (Jwt__SigningKey) in
// production, never in appsettings*.json.
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    // HS256 needs a key of at least 256 bits.
    [Required]
    [MinLength(32)]
    public string SigningKey { get; init; } = string.Empty;

    [Range(1, 1440)]
    public int AccessTokenMinutes { get; init; } = 15;

    // How long a refresh token is valid from its issue; each rotation issues a new one.
    [Range(1, 720)]
    public int RefreshTokenHours { get; init; } = 12;

    // The one place that turns the configured key into a signing key, used both to issue tokens
    // (TokenService) and to validate them (JwtBearer in Program.cs).
    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}
