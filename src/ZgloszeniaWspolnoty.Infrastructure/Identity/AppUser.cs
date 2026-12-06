using Microsoft.AspNetCore.Identity;

namespace ZgloszeniaWspolnoty.Infrastructure.Identity;

// An account of a resident, a staff member or the manager. UserName equals Email.
public sealed class AppUser : IdentityUser<Guid>
{
    // Name shown in the UI; required, at most 100 characters (AppUserConfiguration).
    public string DisplayName { get; set; } = string.Empty;
}
