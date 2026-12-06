using ZgloszeniaWspolnoty.Client.Auth;

namespace ZgloszeniaWspolnoty.Client.Tests;

// After sign-in the client navigates to returnUrl from the query string. Only local paths may
// pass: anything a browser would read as another host must fall back to the home page.
public class AppPathsTests
{
    [Theory]
    [InlineData("/zgloszenia")]
    [InlineData("/kolejka?strona=2")]
    [InlineData("/administracja#konta")]
    public void SafeReturnUrl_LocalPath_IsKept(string returnUrl) =>
        Assert.Equal(returnUrl, AppPaths.SafeReturnUrl(returnUrl));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("zgloszenia")]
    [InlineData("https://evil.example")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("/zgloszenia\\..\\evil")]
    [InlineData("/\t/evil.example")]
    [InlineData("/\n/evil.example")]
    [InlineData("/\r/evil.example")]
    [InlineData("/logowanie")]
    [InlineData("/logowanie?returnUrl=/kolejka")]
    public void SafeReturnUrl_ForeignOrLoginPath_FallsBackToHome(string? returnUrl) =>
        Assert.Equal(AppPaths.Home, AppPaths.SafeReturnUrl(returnUrl));
}
