namespace ZgloszeniaWspolnoty.Contracts.Auth;

// Claim types of the access token: the short JWT names, because the API turns off inbound
// claim mapping. The API's NameClaimType and RoleClaimType point at Name and Role, so
// User.Identity.Name and [Authorize(Roles = ...)] work on them.
public static class AuthClaimTypes
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";
    public const string TokenId = "jti";
}
