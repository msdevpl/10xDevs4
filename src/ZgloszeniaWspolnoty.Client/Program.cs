using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ZgloszeniaWspolnoty.Client;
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

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(apiBaseAddress) });
builder.Services.AddScoped<ApiHealthService>();

await builder.Build().RunAsync();
