namespace ZgloszeniaWspolnoty.Contracts.Auth;

// The single source of role names for the API, the client and the startup account seeder.
// Every account has exactly one role. The Polish labels shown to users live in the client.
public static class AppRoles
{
    public const string Resident = "Resident";
    public const string Staff = "Staff";
    public const string Manager = "Manager";

    public static IReadOnlyList<string> All { get; } = [Resident, Staff, Manager];
}
