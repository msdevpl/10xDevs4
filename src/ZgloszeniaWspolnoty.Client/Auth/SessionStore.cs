using System.Text.Json;
using Microsoft.JSInterop;
using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Client.Auth;

/// <summary>
/// Keeps the session (access token, its expiry, refresh token and the signed-in user) in the
/// browser's sessionStorage, so it survives a page reload (F5) but ends when the tab closes.
/// </summary>
public sealed class SessionStore(IJSRuntime js)
{
    private const string StorageKey = "zgloszenia.session";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<AuthResponse?> LoadAsync()
    {
        var json = await js.InvokeAsync<string?>("sessionStorage.getItem", StorageKey);
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AuthResponse>(json, JsonOptions);
        }
        catch (JsonException)
        {
            // A damaged or outdated entry: drop it and start signed out.
            await ClearAsync();
            return null;
        }
    }

    public async Task SaveAsync(AuthResponse session) =>
        await js.InvokeVoidAsync("sessionStorage.setItem", StorageKey, JsonSerializer.Serialize(session, JsonOptions));

    public async Task ClearAsync() =>
        await js.InvokeVoidAsync("sessionStorage.removeItem", StorageKey);
}
