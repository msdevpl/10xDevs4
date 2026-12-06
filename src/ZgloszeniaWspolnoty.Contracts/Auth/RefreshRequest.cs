namespace ZgloszeniaWspolnoty.Contracts.Auth;

// Body of POST api/auth/refresh and POST api/auth/logout.
public sealed record RefreshRequest(string RefreshToken);
