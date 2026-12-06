using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZgloszeniaWspolnoty.Contracts.Auth;
using ZgloszeniaWspolnoty.Infrastructure.Identity;

namespace ZgloszeniaWspolnoty.Infrastructure.Persistence.Configurations;

// The three roles enter the database as migration data. Every value is a constant: IdentityRole
// generates a random ConcurrencyStamp, which would make each build look like a model change
// (and fail the CI has-pending-model-changes check).
internal sealed class RoleConfiguration : IEntityTypeConfiguration<IdentityRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRole<Guid>> builder)
    {
        builder.ToTable("AspNetRoles", IdentitySchema.Name);

        builder.HasData(
            Role("63cd6632-b416-4a29-aa91-701717f6bc61", AppRoles.Resident, "2acc187e-28f2-4b39-a08c-7b4ec48c428a"),
            Role("551aa1ba-3fdd-45ce-84e0-2c3345b5a4e2", AppRoles.Staff, "e039b265-4700-4e4e-8293-1716832cb35d"),
            Role("755f74ac-5cc7-4887-9f35-6b1562c5b2e0", AppRoles.Manager, "a2112b0b-eeb1-4223-ada1-3146b8a08caf"));
    }

    private static IdentityRole<Guid> Role(string id, string name, string concurrencyStamp) =>
        new()
        {
            Id = Guid.Parse(id),
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            ConcurrencyStamp = concurrencyStamp,
        };
}
