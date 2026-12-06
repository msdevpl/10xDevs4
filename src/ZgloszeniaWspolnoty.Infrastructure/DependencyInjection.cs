using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ZgloszeniaWspolnoty.Application.Auth;
using ZgloszeniaWspolnoty.Infrastructure.Identity;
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

        // Accounts and roles. AddIdentityCore, not AddIdentity: AddIdentity registers cookie
        // schemes and takes over the default authentication scheme. No token providers yet.
        services.AddIdentityCore<AppUser>(options =>
            {
                // The Identity defaults, spelled out because they are the app's password policy.
                options.Password.RequiredLength = 6;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = true;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.Lockout.AllowedForNewUsers = true;

                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager();

        // Startup accounts from the "SeedAccounts" configuration array, created in the background.
        services.AddScoped<AccountSeeder>();
        services.AddHostedService<AccountSeederHostedService>();

        // Sign-in and tokens. The API refuses to start without Jwt:SigningKey (see JwtOptions).
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();

        // Token issue and expiry read the clock through TimeProvider, so tests can move it.
        services.TryAddSingleton(TimeProvider.System);

        return services;
    }
}
