using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.MsSql;
using ZgloszeniaWspolnoty.Infrastructure.Identity;
using ZgloszeniaWspolnoty.Infrastructure.Persistence;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

// Runs the real API in memory (Development environment by default) against one SQL Server
// container per test run, migrated once and shared by every test in the "Api" collection.
// The connection string override also keeps tests away from the developer's compose database,
// which the Development environment would otherwise pick up from user-secrets.
// No test host seeds startup accounts in the background: that would race with the tests and
// pick up the developer's SeedAccounts from user-secrets. AccountSeederTests call the seeder directly.
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Same pinned tag as docker-compose.yml (context/foundation/lessons.md).
    private readonly MsSqlContainer _sqlServer =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU27-GDR2-ubuntu-22.04").Build();

    // Points at the app database, not master (the Testcontainers default), so the schema
    // never lands in the system database. Available after InitializeAsync.
    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        await _sqlServer.StartAsync();

        ConnectionString = new SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "ZgloszeniaWspolnoty",
        }.ConnectionString;

        // MigrateAsync also creates the database.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;
        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync();
    }

    // A fake key for test hosts only. Without a signing key, JwtOptions validation stops every host.
    public const string JwtSigningKey = "integration-tests-only-signing-key-0123456789";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("Jwt:SigningKey", JwtSigningKey);
        // Test hosts share one client address, so sign-ins from every test would use up the
        // per-IP login limit. LoginRateLimitTests lower it on their own host.
        builder.UseSetting(LoginRateLimit.PermitLimitKey, "10000");
        builder.ConfigureTestServices(services =>
        {
            var seederHostedService = services.Single(d =>
                d.ServiceType == typeof(IHostedService)
                && d.ImplementationType == typeof(AccountSeederHostedService));
            services.Remove(seederHostedService);
        });
    }

    // Explicit, because WebApplicationFactory already has a public ValueTask DisposeAsync().
    // Hosts first, then the database they may still use while shutting down.
    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
    }
}
