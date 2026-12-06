using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZgloszeniaWspolnoty.Infrastructure.Persistence;

namespace ZgloszeniaWspolnoty.Infrastructure;

public static class DependencyInjection
{
    // Composition entry point for Infrastructure; later slices register their services here.
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // The running API refuses to start without ConnectionStrings:Default. The design-time
        // tools never start the host, so this validation doesn't run for them.
        services.AddOptions<DatabaseOptions>()
            .BindConfiguration(DatabaseOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // ConnectionStrings:Default: user-secrets locally, the Container App secret
        // (ConnectionStrings__Default) in production. It is read here without validation,
        // so the design-time tools (dotnet ef migrations add/bundle) work without one.
        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(
            configuration.GetConnectionString("Default"),
            sql => sql.EnableRetryOnFailure()));

        return services;
    }
}
