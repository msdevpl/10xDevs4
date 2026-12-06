using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

// The API must refuse to start without a JWT signing key instead of failing on the first sign-in.
[Collection("Api")]
public class AuthConfigurationTests(ApiFactory factory)
{
    [Fact]
    public void Startup_WithoutJwtSigningKey_Fails()
    {
        var app = factory.WithWebHostBuilder(b => b.UseSetting("Jwt:SigningKey", ""));

        Assert.Throws<OptionsValidationException>(() => app.CreateClient());
    }

    [Fact]
    public void Startup_WithTooShortJwtSigningKey_Fails()
    {
        var app = factory.WithWebHostBuilder(b => b.UseSetting("Jwt:SigningKey", "too-short-key"));

        Assert.Throws<OptionsValidationException>(() => app.CreateClient());
    }
}
