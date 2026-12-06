using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Client.Auth;

/// <summary>Polish role names shown to users. The role names themselves live in <see cref="AppRoles"/>.</summary>
public static class RoleLabels
{
    public static string For(string? role) => role switch
    {
        AppRoles.Resident => "Mieszkaniec",
        AppRoles.Manager => "Zarządca",
        AppRoles.Staff => "Pracownik administracji",
        _ => string.Empty,
    };
}
