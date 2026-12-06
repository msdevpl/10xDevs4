using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZgloszeniaWspolnoty.Infrastructure.Identity;

namespace ZgloszeniaWspolnoty.Infrastructure.Persistence.Configurations;

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens", IdentitySchema.Name);

        builder.HasKey(t => t.Id);

        // SHA-256 hex digest.
        builder.Property(t => t.TokenHash)
            .HasMaxLength(64)
            .IsUnicode(false)
            .IsRequired();
        builder.HasIndex(t => t.TokenHash).IsUnique();

        builder.HasIndex(t => t.FamilyId);

        // Rotation sets RevokedAt; the concurrency check makes the UPDATE fail when another
        // request has already revoked the same token.
        builder.Property(t => t.RevokedAt).IsConcurrencyToken();

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
