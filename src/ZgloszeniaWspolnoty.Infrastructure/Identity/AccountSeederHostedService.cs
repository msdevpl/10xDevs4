using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ZgloszeniaWspolnoty.Infrastructure.Identity;

// Runs AccountSeeder once at startup with the "SeedAccounts" configuration array. It seeds in
// the background and only logs failures: an unreachable database must not delay startup or
// crash the app, so /health can report it (503) instead.
public sealed class AccountSeederHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<AccountSeederHostedService> logger) : BackgroundService
{
    public const string SectionName = "SeedAccounts";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Leave the startup path before doing any work.
        await Task.Yield();

        // The section is an array at its root, which doesn't bind to an options class.
        var accounts = configuration.GetSection(SectionName).Get<List<SeedAccount>>() ?? [];

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var seeder = scope.ServiceProvider.GetRequiredService<AccountSeeder>();
            await seeder.SeedAsync(accounts, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is shutting down.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Seeding startup accounts failed.");
        }
    }
}
