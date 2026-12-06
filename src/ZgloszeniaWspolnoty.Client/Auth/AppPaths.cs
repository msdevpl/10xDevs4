using Microsoft.AspNetCore.Components;
using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Client.Auth;

/// <summary>The client's routes that navigation code needs, and which screen each role lands on.</summary>
public static class AppPaths
{
    public const string Home = "/";
    public const string Login = "/logowanie";
    public const string AccessDenied = "/brak-dostepu";
    public const string ResidentHome = "/zgloszenia";
    public const string ManagerHome = "/kolejka";
    public const string StaffHome = "/administracja";

    /// <summary>The role's own screen; <see cref="AccessDenied"/> for an unknown role.</summary>
    public static string HomeFor(string? role) => role switch
    {
        AppRoles.Resident => ResidentHome,
        AppRoles.Manager => ManagerHome,
        AppRoles.Staff => StaffHome,
        _ => AccessDenied,
    };

    /// <summary>The sign-in page with a returnUrl that brings the user back to the current page.</summary>
    public static string LoginReturningHere(NavigationManager navigation)
    {
        var here = "/" + navigation.ToBaseRelativePath(navigation.Uri);
        return IsLoginPath(here) || here == Home
            ? Login
            : $"{Login}?returnUrl={Uri.EscapeDataString(here)}";
    }

    /// <summary>
    /// Where to go after sign-in: <paramref name="returnUrl"/> only when it is a local path
    /// (starts with "/" but not "//"), otherwise "/". Backslashes and control characters are
    /// rejected anywhere: browsers read "\" as "/" and strip tab, CR and LF, so "/\t/evil.com"
    /// would become "//evil.com", another host.
    /// </summary>
    public static string SafeReturnUrl(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl)
        && returnUrl.StartsWith('/')
        && !returnUrl.StartsWith("//", StringComparison.Ordinal)
        && !returnUrl.Any(c => c == '\\' || char.IsControl(c))
        && !IsLoginPath(returnUrl)
            ? returnUrl
            : Home;

    private static bool IsLoginPath(string path) =>
        path.Equals(Login, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(Login + "?", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(Login + "/", StringComparison.OrdinalIgnoreCase);
}
