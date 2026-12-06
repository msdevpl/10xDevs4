using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ZgloszeniaWspolnoty.Infrastructure.Identity;

namespace ZgloszeniaWspolnoty.Infrastructure.Persistence;

// The single unit of work for the app: the ASP.NET Core Identity tables (accounts and roles,
// with Guid keys) plus the app's own entities. The Identity tables and RefreshTokens live in
// schema IdentitySchema.Name, everything else in dbo. Entity configurations live in
// Persistence/Configurations, migrations in Persistence/Migrations in this assembly.
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity's own mapping first, so the configurations below can extend it.
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
