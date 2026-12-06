using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using ZgloszeniaWspolnoty.Contracts.Auth;
using ZgloszeniaWspolnoty.Infrastructure.Identity;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

public sealed record TestUser(string Email, string DisplayName, string Role, string Password);

// Creates accounts directly through UserManager. The database is shared by the whole collection,
// so every account gets its own e-mail address.
public static class TestUsers
{
    public const string Password = "Test-Haslo-1";

    public static async Task<TestUser> CreateAsync(ApiFactory factory, string role = AppRoles.Resident)
    {
        var testUser = new TestUser($"{Guid.NewGuid():N}@example.test", $"Konto testowe {role}", role, Password);

        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser
        {
            UserName = testUser.Email,
            Email = testUser.Email,
            DisplayName = testUser.DisplayName,
        };
        AssertSucceeded(await userManager.CreateAsync(user, testUser.Password));
        AssertSucceeded(await userManager.AddToRoleAsync(user, role));

        return testUser;
    }

    private static void AssertSucceeded(IdentityResult result) =>
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
}
