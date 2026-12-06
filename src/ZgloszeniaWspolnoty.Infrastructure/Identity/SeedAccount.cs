namespace ZgloszeniaWspolnoty.Infrastructure.Identity;

// One entry of the "SeedAccounts" configuration array: user-secrets locally,
// SeedAccounts__0__Email, ... in production, with Password through a Container Apps secretref.
public sealed class SeedAccount
{
    public string Email { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    // One of AppRoles.All.
    public string Role { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;
}
