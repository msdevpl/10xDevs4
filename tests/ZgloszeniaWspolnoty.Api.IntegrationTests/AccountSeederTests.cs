using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using ZgloszeniaWspolnoty.Contracts.Auth;
using ZgloszeniaWspolnoty.Infrastructure.Identity;

namespace ZgloszeniaWspolnoty.Api.IntegrationTests;

// The startup account seeder, called directly (ApiFactory removes its hosted service). The
// database is shared by the whole collection, so every test uses its own e-mail addresses.
[Collection("Api")]
public class AccountSeederTests(ApiFactory factory)
{
    private const string Password = "Start-Haslo-1";

    [Fact]
    public async Task Seed_NewAccount_CreatesItWithItsRole()
    {
        var account = NewAccount(AppRoles.Staff);

        await SeedAsync(account);

        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await userManager.FindByEmailAsync(account.Email);
        Assert.NotNull(user);
        Assert.Equal(account.Email, user.UserName);
        Assert.Equal(account.DisplayName, user.DisplayName);
        Assert.Equal([AppRoles.Staff], await userManager.GetRolesAsync(user));
        Assert.True(await userManager.CheckPasswordAsync(user, Password));
    }

    [Fact]
    public async Task Seed_ExistingAccount_KeepsItsPasswordRoleAndName()
    {
        var account = NewAccount(AppRoles.Resident);
        await SeedAsync(account);

        await SeedAsync(new SeedAccount
        {
            Email = account.Email,
            DisplayName = "Zmieniona nazwa",
            Role = AppRoles.Manager,
            Password = "Inne-Haslo-2",
        });

        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await userManager.FindByEmailAsync(account.Email);
        Assert.NotNull(user);
        Assert.True(await userManager.CheckPasswordAsync(user, Password));
        Assert.False(await userManager.CheckPasswordAsync(user, "Inne-Haslo-2"));
        Assert.Equal(account.DisplayName, user.DisplayName);
        Assert.Equal([AppRoles.Resident], await userManager.GetRolesAsync(user));
    }

    [Fact]
    public async Task Seed_PasswordBreakingPolicy_SkipsEntryAndCreatesNextOne()
    {
        var weak = NewAccount(AppRoles.Resident, password: "abc");
        var next = NewAccount(AppRoles.Resident);

        await SeedAsync(weak, next);

        Assert.Null(await FindAsync(weak.Email));
        Assert.NotNull(await FindAsync(next.Email));
    }

    [Fact]
    public async Task Seed_UnknownRole_SkipsEntryAndCreatesNextOne()
    {
        var unknownRole = NewAccount("Admin");
        var next = NewAccount(AppRoles.Manager);

        await SeedAsync(unknownRole, next);

        Assert.Null(await FindAsync(unknownRole.Email));
        Assert.NotNull(await FindAsync(next.Email));
    }

    [Fact]
    public async Task Seed_EmptyList_DoesNothing()
    {
        var exception = await Record.ExceptionAsync(() => SeedAsync());

        Assert.Null(exception);
    }

    private static SeedAccount NewAccount(string role, string password = Password) =>
        new()
        {
            Email = $"{Guid.NewGuid():N}@example.test",
            DisplayName = $"Konto testowe {role}",
            Role = role,
            Password = password,
        };

    private async Task SeedAsync(params SeedAccount[] accounts)
    {
        using var scope = factory.Services.CreateScope();
        var seeder = scope.ServiceProvider.GetRequiredService<AccountSeeder>();
        await seeder.SeedAsync(accounts, CancellationToken.None);
    }

    private async Task<AppUser?> FindAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        return await userManager.FindByEmailAsync(email);
    }
}
