using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Components;

namespace ZgloszeniaWspolnoty.Client.Auth;

/// <summary>
/// Attaches the access token to every request of the "Api" client and keeps it fresh: refreshes it
/// shortly before it expires, and on a 401 refreshes once and retries the request once. When the
/// refresh is rejected, the session is already cleared, so it sends the user to the sign-in page.
/// </summary>
public sealed class BearerTokenHandler(AuthSession session, NavigationManager navigation) : DelegatingHandler
{
    private const string Scheme = "Bearer";

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var accessToken = await session.GetAccessTokenAsync(cancellationToken);
        if (accessToken is null)
        {
            GoToLogin();
            return new HttpResponseMessage(HttpStatusCode.Unauthorized) { RequestMessage = request };
        }

        request.Headers.Authorization = new AuthenticationHeaderValue(Scheme, accessToken);
        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }

        var refreshedToken = await session.RefreshAsync(accessToken, cancellationToken);
        if (refreshedToken is null)
        {
            GoToLogin();
            return response;
        }

        response.Dispose();
        request.Headers.Authorization = new AuthenticationHeaderValue(Scheme, refreshedToken);
        return await base.SendAsync(request, cancellationToken);
    }

    private void GoToLogin() => navigation.NavigateTo(AppPaths.LoginReturningHere(navigation), replace: true);
}
