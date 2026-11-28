var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    // Lets the browser debugger attach to the Blazor WASM client hosted by this API.
    app.UseWebAssemblyDebugging();
}

app.UseHttpsRedirection();

// Serve the Blazor WebAssembly client (ZgloszeniaWspolnoty.Client) from this API:
// one origin for UI and API, so no CORS is needed. MapStaticAssets also serves the
// client's _framework/ files (do not add the older UseBlazorFrameworkFiles: it clashes).
app.MapStaticAssets();

app.UseAuthorization();

app.MapControllers();

// Any non-API, non-file route (e.g. /weather after a page refresh) returns the client's
// index.html so Blazor's router can handle it.
app.MapFallbackToFile("index.html");

app.Run();
