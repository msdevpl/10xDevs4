namespace ZgloszeniaWspolnoty.Client.Services;

/// <summary>
/// Checks whether the API is reachable and ready, using its anonymous <c>/health</c> endpoint
/// (through the client without the token handler).
/// </summary>
public sealed class ApiHealthService(IHttpClientFactory httpClientFactory, ILogger<ApiHealthService> logger)
{
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(5);

    /// <returns>
    /// <c>true</c> when the API answers <c>/health</c> with a success status;
    /// <c>false</c> when it is down, unreachable (incl. CORS rejection), unhealthy or too slow.
    /// </returns>
    public async Task<bool> IsApiReadyAsync(CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(CheckTimeout);

        var http = httpClientFactory.CreateClient(ApiHttpClients.Anonymous);
        try
        {
            using var response = await http.GetAsync("health", timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("API health check returned {StatusCode}", (int)response.StatusCode);
            }

            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException ex)
        {
            // In the browser this also covers "connection refused" and CORS rejections.
            logger.LogWarning(ex, "API health check failed: API unreachable at {BaseAddress}", http.BaseAddress);
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("API health check timed out after {Timeout}", CheckTimeout);
            return false;
        }
    }
}
