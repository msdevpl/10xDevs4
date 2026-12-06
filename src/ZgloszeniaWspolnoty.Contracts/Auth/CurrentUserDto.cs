namespace ZgloszeniaWspolnoty.Contracts.Auth;

// The signed-in user. Role is one of AppRoles.
public sealed record CurrentUserDto(string Email, string DisplayName, string Role);
