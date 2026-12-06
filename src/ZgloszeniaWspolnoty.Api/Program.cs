using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ZgloszeniaWspolnoty.Api;
using ZgloszeniaWspolnoty.Contracts.Auth;
using ZgloszeniaWspolnoty.Infrastructure;
using ZgloszeniaWspolnoty.Infrastructure.Identity;
using ZgloszeniaWspolnoty.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// Data access (AppDbContext on SQL Server, connection string ConnectionStrings:Default),
// accounts and token issuing (JwtOptions, section "Jwt").
builder.Services.AddInfrastructure(builder.Configuration);

// Bearer tokens issued by TokenService. The parameters come from the validated JwtOptions, read
// when the scheme is first used, so configuration overrides (tests, environment) apply.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
    {
        var jwt = jwtOptions.Value;
        // Keep the short JWT claim names (sub, email, name, role) instead of mapping them to
        // the long WS-* URIs; otherwise NameClaimType/RoleClaimType below would find nothing.
        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwt.CreateSigningKey(),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            // The default 5 minutes would stretch a 15-minute token to 20.
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = AuthClaimTypes.Name,
            RoleClaimType = AuthClaimTypes.Role,
        };
    });

// Every endpoint requires a signed-in user unless it opts out with [AllowAnonymous] /
// AllowAnonymous(), so a new endpoint can't be left unprotected by accident.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// Per-IP limit on POST /api/auth/login (LoginRateLimit).
builder.Services.AddLoginRateLimit(builder.Configuration);

// Readiness probe used by the client, Azure Container Apps and the deploy smoke test.
// The "database" check opens a connection through AppDbContext.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database");

// CanConnectAsync retries login failures and timeouts for up to a minute, so without a limit
// an unreachable database keeps /health busy far longer than any probe waits.
// AddDbContextCheck has no timeout parameter, hence the post-registration tweak.
builder.Services.Configure<HealthCheckServiceOptions>(options =>
    options.Registrations.Single(r => r.Name == "database").Timeout = TimeSpan.FromSeconds(8));

// The Blazor WASM client is deployed separately (different origin), so the browser
// needs CORS permission to call this API. Allowed origins come from configuration
// (Cors:AllowedOrigins): localhost in appsettings.Development.json, the real client
// URL via environment variables / Container Apps settings in production.
const string ClientCorsPolicy = "Client";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddPolicy(ClientCorsPolicy, policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        // Kept for the planned SignalR (tech-stack.md), which needs credentials on cross-origin
        // negotiate and transport requests.
        .AllowCredentials()));

// Azure Container Apps terminates TLS at its ingress (Envoy) and forwards plain HTTP with
// X-Forwarded-* headers. Envoy's addresses aren't fixed, so trust the headers from any proxy;
// the app is only reachable through the ingress.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

// Must run first: later middleware (e.g. UseHttpsRedirection) needs the original scheme.
app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseHttpsRedirection();

app.UseCors(ClientCorsPolicy);

// After UseForwardedHeaders, so the limiter partitions by the client IP, not the ingress.
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// 200 "Healthy" when the API and the database are ready, 503 "Unhealthy" when a registered
// check fails. The plain-text body is what the client and the probes rely on; keep it.
// Anonymous: the probes and the signed-out client call it.
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();
