using System.Text.Json;
using Microsoft.JSInterop;
using ZgloszeniaWspolnoty.Contracts.Auth;

namespace ZgloszeniaWspolnoty.Client.Auth;

/// <summary>
/// Keeps the session (access token, its expiry, refresh token and the signed-in user) in the
/// browser's sessionStorage, so it survives a page reload (F5) but ends when the tab closes.
/// </summary>
/// <remarks>
/// A duplicated tab gets a copy of sessionStorage. Two tabs refreshing the same token family
/// would trip the API's reuse detection and sign both out, so each session is tied to the tab
/// that created it through a marker kept in sessionStorage and in <c>window.name</c> (which is
/// not copied). A session whose marker doesn't match the tab is dropped locally, without a
/// server sign-out, which would revoke the original tab's session too.
/// </remarks>
public sealed class SessionStore(IJSRuntime js)
{
    private const string StorageKey = "zgloszenia.session";
    private const string TabMarkerKey = "zgloszenia.tab";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private Task<IJSObjectReference>? tabMarkerModule;

    public async Task<AuthResponse?> LoadAsync()
    {
        var json = await js.InvokeAsync<string?>("sessionStorage.getItem", StorageKey);
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        var storedMarker = await js.InvokeAsync<string?>("sessionStorage.getItem", TabMarkerKey);
        if (storedMarker is not null && storedMarker != await GetTabMarkerAsync())
        {
            // Copied from another tab: that tab keeps the session, this one signs in again.
            await ClearAsync();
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

    public async Task SaveAsync(AuthResponse session)
    {
        var marker = await GetTabMarkerAsync();
        if (marker is null)
        {
            marker = Guid.NewGuid().ToString("N");
            var module = await GetTabMarkerModuleAsync();
            await module.InvokeVoidAsync("setTabMarker", marker);
        }

        await js.InvokeVoidAsync("sessionStorage.setItem", TabMarkerKey, marker);
        await js.InvokeVoidAsync("sessionStorage.setItem", StorageKey, JsonSerializer.Serialize(session, JsonOptions));
    }

    public async Task ClearAsync()
    {
        await js.InvokeVoidAsync("sessionStorage.removeItem", StorageKey);
        await js.InvokeVoidAsync("sessionStorage.removeItem", TabMarkerKey);
    }

    private async Task<string?> GetTabMarkerAsync()
    {
        var module = await GetTabMarkerModuleAsync();
        return await module.InvokeAsync<string?>("getTabMarker");
    }

    private Task<IJSObjectReference> GetTabMarkerModuleAsync() =>
        tabMarkerModule ??= js.InvokeAsync<IJSObjectReference>("import", "./js/tab-marker.js").AsTask();
}
