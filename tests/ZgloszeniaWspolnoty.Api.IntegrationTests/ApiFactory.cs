using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;
using ZgloszeniaWspolnoty.Infrastructure.Persistence;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

// Runs the real API in memory (Development environment by default) against one SQL Server
// container per test run, migrated once and shared by every test in the "Api" collection.
// The connection string override also keeps tests away from the developer's compose database,
// which the Development environment would otherwise pick up from user-secrets.
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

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

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);

    // Explicit, because WebApplicationFactory already has a public ValueTask DisposeAsync().
    async Task IAsyncLifetime.DisposeAsync()
    {
        await _sqlServer.DisposeAsync();
        await base.DisposeAsync();
    }
}
