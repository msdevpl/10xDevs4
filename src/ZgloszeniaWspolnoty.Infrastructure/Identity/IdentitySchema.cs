namespace ZgloszeniaWspolnoty.Infrastructure.Identity;

// The database schema of the accounts module: the Identity tables and RefreshTokens. Set per
// entity with ToTable, not HasDefaultSchema, so later tables and __EFMigrationsHistory stay in dbo.
// Moving tables between schemas is not additive, so this name must not change once deployed.
public static class IdentitySchema
{
    public const string Name = "identity";
}
