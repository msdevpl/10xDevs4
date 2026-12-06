using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZgloszeniaWspolnoty.Infrastructure.Identity;

namespace ZgloszeniaWspolnoty.Infrastructure.Persistence.Configurations;

// Moves the Identity tables that need no other configuration into the identity schema, keeping
// Identity's table names. Users, roles and refresh tokens do the same in their own configurations.
internal sealed class IdentityTablesConfiguration :
    IEntityTypeConfiguration<IdentityUserRole<Guid>>,
    IEntityTypeConfiguration<IdentityUserClaim<Guid>>,
    IEntityTypeConfiguration<IdentityUserLogin<Guid>>,
    IEntityTypeConfiguration<IdentityUserToken<Guid>>,
    IEntityTypeConfiguration<IdentityRoleClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserRole<Guid>> builder) =>
        builder.ToTable("AspNetUserRoles", IdentitySchema.Name);

    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> builder) =>
        builder.ToTable("AspNetUserClaims", IdentitySchema.Name);

    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> builder) =>
        builder.ToTable("AspNetUserLogins", IdentitySchema.Name);

    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> builder) =>
        builder.ToTable("AspNetUserTokens", IdentitySchema.Name);

    public void Configure(EntityTypeBuilder<IdentityRoleClaim<Guid>> builder) =>
        builder.ToTable("AspNetRoleClaims", IdentitySchema.Name);
}
