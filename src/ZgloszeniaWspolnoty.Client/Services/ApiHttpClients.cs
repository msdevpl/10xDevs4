namespace ZgloszeniaWspolnoty.Client.Services;

/// <summary>Names of the HTTP clients for the API, registered in Program.cs.</summary>
public static class ApiHttpClients
{
    /// <summary>
    /// For every protected API call: <see cref="Auth.BearerTokenHandler"/> attaches and refreshes
    /// the access token.
    /// </summary>
    public const string Authenticated = "Api";

    /// <summary>
    /// Without the token handler, only for anonymous endpoints: <c>/health</c> and
    /// <c>/api/auth/*</c> (the handler refreshes through them, so it must not wrap them).
    /// </summary>
    public const string Anonymous = "ApiAnonymous";
}
