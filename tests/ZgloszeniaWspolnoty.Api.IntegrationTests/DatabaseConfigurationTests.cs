using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

// The API must refuse to start without a connection string instead of failing on the
// first database call.
[Collection("Api")]
public class DatabaseConfigurationTests(ApiFactory factory)
{
    [Fact]
    public void Startup_WithoutConnectionString_Fails()
    {
        var app = factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Default", ""));

        Assert.Throws<OptionsValidationException>(() => app.CreateClient());
    }
}
