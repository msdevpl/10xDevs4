using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ZgloszeniaWspolnoty.Api;

// Per-IP limit on sign-in attempts. Account lockout (5 attempts, 5 minutes) stops guessing one
// password, but anyone who knows an e-mail could keep that account locked forever, and spraying
// one password over many accounts never trips a lockout. The client IP comes from
// X-Forwarded-For (UseForwardedHeaders runs first), so this works behind the Container Apps
// ingress. In-memory state is per replica: fine with maxReplicas=1.
public static class LoginRateLimit
{
    public const string Policy = "login";

    // Attempts per IP per minute. Generous, because residents may share one public IP (NAT).
    public const string PermitLimitKey = "RateLimiting:LoginPermitLimit";
    private const int DefaultPermitLimit = 10;

    public static IServiceCollection AddLoginRateLimit(this IServiceCollection services, IConfiguration configuration)
    {
        var permitLimit = configuration.GetValue(PermitLimitKey, DefaultPermitLimit);

        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Policy, context =>
                context.Connection.RemoteIpAddress is { } ip
                    ? RateLimitPartition.GetFixedWindowLimiter(ip.ToString(), _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    })
                    : RateLimitPartition.GetNoLimiter("no-ip"));

            // Same shape as the other sign-in failures: ProblemDetails whose title the client shows.
            options.OnRejected = (context, cancellationToken) =>
            {
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Zbyt wiele prób logowania. Spróbuj ponownie za minutę.",
                };
                return new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
                    problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json", cancellationToken));
            };
        });
    }
}
