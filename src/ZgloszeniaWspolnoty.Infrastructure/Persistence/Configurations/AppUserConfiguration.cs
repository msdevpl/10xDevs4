using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZgloszeniaWspolnoty.Infrastructure.Identity;

namespace ZgloszeniaWspolnoty.Infrastructure.Persistence.Configurations;

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public const int DisplayNameMaxLength = 100;

    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.ToTable("AspNetUsers", IdentitySchema.Name);

        builder.Property(u => u.DisplayName)
            .HasMaxLength(DisplayNameMaxLength)
            .IsRequired();
    }
}
