var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// Readiness probe used by the client (and later by Azure Container Apps).
// Checks for dependencies (e.g. the database via AddDbContextCheck) get added here.
builder.Services.AddHealthChecks();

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
        .AllowAnyMethod()));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseCors(ClientCorsPolicy);

app.UseAuthorization();

app.MapControllers();

// 200 "Healthy" when the API is ready, 503 "Unhealthy" when a registered check fails.
app.MapHealthChecks("/health");

app.Run();
