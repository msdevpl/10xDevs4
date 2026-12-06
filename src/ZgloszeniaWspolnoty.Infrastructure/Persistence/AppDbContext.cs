using Microsoft.EntityFrameworkCore;

namespace ZgloszeniaWspolnoty.Infrastructure.Persistence;

// The single unit of work for the app. No entities yet: the InitialCreate migration only
// creates __EFMigrationsHistory. Later slices add their DbSets and configurations here.
// Migrations live in Persistence/Migrations in this assembly.
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options);
