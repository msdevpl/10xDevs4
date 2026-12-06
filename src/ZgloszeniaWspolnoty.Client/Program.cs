using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;
using ZgloszeniaWspolnoty.Client;
using ZgloszeniaWspolnoty.Client.Auth;
using ZgloszeniaWspolnoty.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The API runs as a separate service, so its address comes from configuration
// (wwwroot/appsettings.{Environment}.json), not from the page's own origin.
var apiBaseAddress = builder.Configuration["ApiBaseAddress"];
if (string.IsNullOrWhiteSpace(apiBaseAddress))
{
    throw new InvalidOperationException(
        "ApiBaseAddress is not configured. Set it in wwwroot/appsettings.json (or appsettings.{Environment}.json).");
}

var apiBaseUri = new Uri(apiBaseAddress);

builder.Services.AddMudServices();
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();

// Session services are singletons: IHttpClientFactory resolves BearerTokenHandler in its own DI
// scope, and the handler must see the same session as the AuthenticationStateProvider.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SessionStore>();
builder.Services.AddSingleton<AuthApiClient>();
builder.Services.AddSingleton<AuthSession>();
builder.Services.AddSingleton<AuthenticationStateProvider, JwtAuthenticationStateProvider>();
builder.Services.AddTransient<BearerTokenHandler>();

// Protected API calls go through "Api"; the plain client serves /health and /api/auth/* only.
builder.Services.AddHttpClient(ApiHttpClients.Authenticated, client => client.BaseAddress = apiBaseUri)
    .AddHttpMessageHandler<BearerTokenHandler>();
builder.Services.AddHttpClient(ApiHttpClients.Anonymous, client => client.BaseAddress = apiBaseUri);

builder.Services.AddScoped<ApiHealthService>();

await builder.Build().RunAsync();
