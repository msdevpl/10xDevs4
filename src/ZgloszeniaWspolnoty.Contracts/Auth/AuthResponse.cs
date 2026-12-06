namespace ZgloszeniaWspolnoty.Contracts.Auth;

// A new token pair, returned by sign-in and by refresh. The refresh token is single-use:
// every refresh returns a new one and revokes the old one.
public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    CurrentUserDto User);
