namespace ZgloszeniaWspolnoty.Contracts.Auth;

// Routes of the accounts module's sign-in endpoints, relative to the API base address.
public static class AuthRoutes
{
    public const string Login = "api/auth/login";
    public const string Refresh = "api/auth/refresh";
    public const string Logout = "api/auth/logout";
    public const string Me = "api/me";
}
