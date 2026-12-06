using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using ZgloszeniaWspolnoty.Contracts.Auth;
using ZgloszeniaWspolnoty.Infrastructure.Persistence.Configurations;

namespace ZgloszeniaWspolnoty.Infrastructure.Identity;

// Creates the startup accounts that don't exist yet. It never changes an existing account
// (password, role or name), so it is safe to run at every start. With scale-to-zero that means
// every cold start, hence entries are logged by index and role only: never the e-mail, never
// the password.
public sealed class AccountSeeder(UserManager<AppUser> userManager, ILogger<AccountSeeder> logger)
{
    public async Task SeedAsync(IReadOnlyList<SeedAccount> accounts, CancellationToken cancellationToken)
    {
        // Nothing to do, so don't touch the database (it may be unreachable).
        if (accounts.Count == 0)
        {
            return;
        }

        for (var index = 0; index < accounts.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await SeedAccountAsync(index, accounts[index]);
        }
    }

    private async Task SeedAccountAsync(int index, SeedAccount account)
    {
        if (string.IsNullOrWhiteSpace(account.Email)
            || string.IsNullOrWhiteSpace(account.DisplayName)
            || account.DisplayName.Length > AppUserConfiguration.DisplayNameMaxLength
            || string.IsNullOrEmpty(account.Password))
        {
            logger.LogError(
                "Seed account {Index} is incomplete (Email, DisplayName up to {MaxLength} characters and Password are required); skipped.",
                index,
                AppUserConfiguration.DisplayNameMaxLength);
            return;
        }

        if (await userManager.FindByEmailAsync(account.Email) is not null)
        {
            logger.LogInformation("Seed account {Index} ({Role}) already exists; skipped.", index, account.Role);
            return;
        }

        if (!AppRoles.All.Contains(account.Role, StringComparer.Ordinal))
        {
            logger.LogError(
                "Seed account {Index} has unknown role {Role} (expected one of {Roles}); skipped.",
                index,
                account.Role,
                string.Join(", ", AppRoles.All));
            return;
        }

        var user = new AppUser
        {
            // UserNameIndex is unique, EmailIndex isn't: the user name guards against duplicates.
            UserName = account.Email,
            Email = account.Email,
            DisplayName = account.DisplayName,
        };

        // Applies the password policy and the user validators (e.g. a unique e-mail).
        var created = await userManager.CreateAsync(user, account.Password);
        if (!created.Succeeded)
        {
            LogIdentityErrors(index, account.Role, created);
            return;
        }

        var addedToRole = await userManager.AddToRoleAsync(user, account.Role);
        if (!addedToRole.Succeeded)
        {
            // Every account has exactly one role: don't leave one without it.
            LogIdentityErrors(index, account.Role, addedToRole);
            await userManager.DeleteAsync(user);
            return;
        }

        logger.LogInformation("Seed account {Index} ({Role}) created.", index, account.Role);
    }

    // Error codes only: some Identity descriptions quote the user name, which is the e-mail.
    private void LogIdentityErrors(int index, string role, IdentityResult result) =>
        logger.LogError(
            "Seed account {Index} ({Role}) was not created: {Errors}; skipped.",
            index,
            role,
            string.Join(", ", result.Errors.Select(e => e.Code)));
}
