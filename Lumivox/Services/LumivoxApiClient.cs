using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Models;

namespace Lumivox.Services;

public sealed class LumivoxApiClient
{
    private readonly HttpClient _http;
    private readonly ISessionStore _sessionStore;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private string? _accessToken;
    private string? _refreshToken;
    private UserDto? _currentUser;

    public string BaseUrl { get; private set; }
    public string? AccessToken => _accessToken;
    public UserDto? CurrentUser => _currentUser;
    public bool IsAuthenticated => !string.IsNullOrEmpty(_accessToken) && _currentUser is not null;

    public LumivoxApiClient(HttpClient http, ISessionStore sessionStore)
    {
        _http = http;
        _sessionStore = sessionStore;

        var settings = sessionStore.LoadLocalSettings();
        BaseUrl = string.IsNullOrWhiteSpace(settings.ServerUrl) ? SessionStore.DefaultProductionServerUrl : settings.ServerUrl.TrimEnd('/');
        _http.BaseAddress = new Uri(BaseUrl);
        _http.Timeout = TimeSpan.FromSeconds(45);
    }

    public void SetBaseUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        BaseUrl = url.TrimEnd('/');
        _http.BaseAddress = new Uri(BaseUrl);
    }

    public void RestoreSession(StoredSession session)
    {
        _accessToken = session.AccessToken;
        _refreshToken = session.RefreshToken;
        _currentUser = session.User;
        if (!string.IsNullOrWhiteSpace(session.ServerUrl))
            SetBaseUrl(session.ServerUrl);
    }

    public void ClearSession()
    {
        _accessToken = null;
        _refreshToken = null;
        _currentUser = null;
        _sessionStore.ClearSession();
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest req, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsJsonAsync("/api/auth/register", req, ct);
        await EnsureSuccessAsync(resp, ct);
        var auth = (await resp.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken: ct))!;
        ApplyAuth(auth);
        return auth;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest req, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsJsonAsync("/api/auth/login", req, ct);
        await EnsureSuccessAsync(resp, ct);
        var auth = (await resp.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken: ct))!;
        ApplyAuth(auth);
        return auth;
    }

    public async Task<bool> TryRefreshAsync(CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(_refreshToken)) return false;
        await _refreshLock.WaitAsync(ct);
        try
        {
            using var resp = await _http.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(_refreshToken), ct);
            if (!resp.IsSuccessStatusCode) return false;
            var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken: ct);
            if (auth is null) return false;
            ApplyAuth(auth);
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task LogoutAsync(CancellationToken ct = default)
    {
        try
        {
            await SendAsync(HttpMethod.Post, "/api/auth/logout", new RefreshTokenRequest(_refreshToken ?? ""), ct);
        }
        catch
        {
            // ignore on logout
        }
        ClearSession();
    }

    public Task<UserDto> GetMeAsync(CancellationToken ct = default)
        => GetAsync<UserDto>("/api/users/me", ct);

    public Task<UserDto> UpdateProfileAsync(UpdateProfileRequest req, CancellationToken ct = default)
        => PatchAsync<UserDto>("/api/users/me", req, ct);

    public Task<UserSettingsDto> GetSettingsAsync(CancellationToken ct = default)
        => GetAsync<UserSettingsDto>("/api/users/me/settings", ct);

    public Task<UserSettingsDto> UpdateSettingsAsync(UserSettingsDto dto, CancellationToken ct = default)
        => PutAsync<UserSettingsDto>("/api/users/me/settings", dto, ct);

    public Task<List<UserDto>> GetFriendsAsync(CancellationToken ct = default)
        => GetAsync<List<UserDto>>("/api/users/friends", ct);

    public Task<List<FriendRequestDto>> GetKnocksAsync(CancellationToken ct = default)
        => GetAsync<List<FriendRequestDto>>("/api/users/knocks", ct);

    public Task<FriendRequestDto> SendKnockAsync(SendFriendRequestDto req, CancellationToken ct = default)
        => PostAsync<FriendRequestDto>("/api/users/knocks", req, ct);

    public Task AcceptKnockAsync(Guid requestId, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, $"/api/users/knocks/{requestId}/accept", null, ct);

    public Task IgnoreKnockAsync(Guid requestId, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Post, $"/api/users/knocks/{requestId}/ignore", null, ct);

    public Task<List<ServerDto>> GetMyServersAsync(CancellationToken ct = default)
        => GetAsync<List<ServerDto>>("/api/servers", ct);

    public Task<List<ServerDto>> ExploreServersAsync(CancellationToken ct = default)
        => GetAsync<List<ServerDto>>("/api/servers/explore", ct);

    public Task<ServerDto> CreateServerAsync(CreateServerRequest req, CancellationToken ct = default)
        => PostAsync<ServerDto>("/api/servers", req, ct);

    public Task<ServerDto> JoinServerAsync(Guid serverId, CancellationToken ct = default)
        => PostAsync<ServerDto>($"/api/servers/{serverId}/join", new { }, ct);

    public Task<List<MemberDto>> GetMembersAsync(Guid serverId, CancellationToken ct = default)
        => GetAsync<List<MemberDto>>($"/api/servers/{serverId}/members", ct);

    public Task<List<AppIntegrationDto>> GetAppsAsync(Guid serverId, CancellationToken ct = default)
        => GetAsync<List<AppIntegrationDto>>($"/api/servers/{serverId}/apps", ct);

    public Task<AppIntegrationDto> ToggleAppAsync(Guid serverId, string appKey, bool isEnabled, CancellationToken ct = default)
        => PutAsync<AppIntegrationDto>($"/api/servers/{serverId}/apps/{Uri.EscapeDataString(appKey)}", new ToggleAppRequest(isEnabled), ct);

    public Task<List<EventItemDto>> GetEventsAsync(Guid serverId, CancellationToken ct = default)
        => GetAsync<List<EventItemDto>>($"/api/servers/{serverId}/events", ct);

    public Task<EventItemDto> ToggleEventInterestAsync(Guid serverId, Guid eventId, CancellationToken ct = default)
        => PostAsync<EventItemDto>($"/api/servers/{serverId}/events/{eventId}/interest", new { }, ct);

    public Task SetServerAiAsync(Guid serverId, bool enabled, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Patch, $"/api/servers/{serverId}/ai", new ToggleAppRequest(enabled), ct);

    public Task<PagedMessagesResponse> GetMessagesAsync(Guid channelId, Guid? beforeId = null, int take = 40, CancellationToken ct = default)
    {
        var url = $"/api/channels/{channelId}/messages?take={take}" + (beforeId.HasValue ? $"&beforeId={beforeId}" : "");
        return GetAsync<PagedMessagesResponse>(url, ct);
    }

    public Task<List<MessageDto>> SearchMessagesAsync(Guid channelId, string q, CancellationToken ct = default)
        => GetAsync<List<MessageDto>>($"/api/channels/{channelId}/messages/search?q={Uri.EscapeDataString(q)}", ct);

    public Task<List<MessageDto>> GetPinsAsync(Guid channelId, CancellationToken ct = default)
        => GetAsync<List<MessageDto>>($"/api/channels/{channelId}/pins", ct);

    public Task<MessageDto> SendMessageAsync(Guid channelId, SendMessageRequest req, CancellationToken ct = default)
        => PostAsync<MessageDto>($"/api/channels/{channelId}/messages", req, ct);

    public Task<MessageDto> EditMessageAsync(Guid channelId, Guid messageId, string content, CancellationToken ct = default)
        => PatchAsync<MessageDto>($"/api/channels/{channelId}/messages/{messageId}", new EditMessageRequest(content), ct);

    public Task DeleteMessageAsync(Guid channelId, Guid messageId, CancellationToken ct = default)
        => SendNoContentAsync(HttpMethod.Delete, $"/api/channels/{channelId}/messages/{messageId}", null, ct);

    public Task<MessageDto> TogglePinAsync(Guid channelId, Guid messageId, CancellationToken ct = default)
        => PostAsync<MessageDto>($"/api/channels/{channelId}/messages/{messageId}/pin", new { }, ct);

    public Task<MessageDto> ToggleReactionAsync(Guid channelId, Guid messageId, string emoji, CancellationToken ct = default)
        => PostAsync<MessageDto>($"/api/channels/{channelId}/messages/{messageId}/reactions", new ToggleReactionRequest(emoji), ct);

    public Task<MessageDto> DismissFlagAsync(Guid channelId, Guid messageId, CancellationToken ct = default)
        => PostAsync<MessageDto>($"/api/channels/{channelId}/messages/{messageId}/dismiss-flag", new { }, ct);

    public Task<AiStatusDto> GetAiStatusAsync(Guid channelId, CancellationToken ct = default)
        => GetAsync<AiStatusDto>($"/api/channels/{channelId}/ai/status", ct);

    public Task<ChannelSummaryResponse> SummarizeChannelAsync(Guid channelId, int lastN = 30, CancellationToken ct = default)
        => PostAsync<ChannelSummaryResponse>($"/api/channels/{channelId}/ai/summarize?lastN={lastN}", new { }, ct);

    public Task<SmartRepliesResponse> GetSmartRepliesAsync(Guid channelId, CancellationToken ct = default)
        => PostAsync<SmartRepliesResponse>($"/api/channels/{channelId}/ai/smart-replies", new { }, ct);

    public Task<TranslationResponse> TranslateMessageAsync(Guid channelId, Guid messageId, string targetLanguage, CancellationToken ct = default)
        => PostAsync<TranslationResponse>($"/api/channels/{channelId}/messages/{messageId}/translate", new TranslateMessageRequest(targetLanguage), ct);

    public async Task<AttachmentDto> UploadAttachmentAsync(string filePath, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent();
        await using var fs = File.OpenRead(filePath);
        using var streamContent = new StreamContent(fs);
        form.Add(streamContent, "file", Path.GetFileName(filePath));

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/attachments") { Content = form };
        if (!string.IsNullOrEmpty(_accessToken))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

        using var resp = await _http.SendAsync(req, ct);
        await EnsureSuccessAsync(resp, ct);
        return (await resp.Content.ReadFromJsonAsync<AttachmentDto>(cancellationToken: ct))!;
    }

    public async Task<bool> IsGifProviderConfiguredAsync(CancellationToken ct = default)
    {
        try
        {
            using var resp = await SendAsync(HttpMethod.Get, "/api/gifs/status", null, ct);
            if (!resp.IsSuccessStatusCode) return false;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            return doc.RootElement.TryGetProperty("configured", out var c) && c.GetBoolean();
        }
        catch
        {
            return false;
        }
    }

    public Task<List<GifResultDto>> SearchGifsAsync(string query, CancellationToken ct = default)
        => GetAsync<List<GifResultDto>>($"/api/gifs/search?q={Uri.EscapeDataString(query)}", ct);

    public async Task<IReadOnlyList<IceServerDto>> GetIceServersAsync(CancellationToken ct = default)
    {
        try
        {
            return await GetAsync<List<IceServerDto>>("/api/voice/ice-servers", ct);
        }
        catch
        {
            return [new IceServerDto("stun:stun.l.google.com:19302")];
        }
    }

    private void ApplyAuth(AuthResponse auth)
    {
        _accessToken = auth.AccessToken;
        _refreshToken = auth.RefreshToken;
        _currentUser = auth.User;
        _sessionStore.SaveSession(new StoredSession(auth.AccessToken, auth.RefreshToken, auth.ExpiresAt, auth.User, BaseUrl));
    }

    private async Task<T> GetAsync<T>(string url, CancellationToken ct)
    {
        using var resp = await SendAsync(HttpMethod.Get, url, null, ct);
        await EnsureSuccessAsync(resp, ct);
        return (await resp.Content.ReadFromJsonAsync<T>(cancellationToken: ct))!;
    }

    private async Task<T> PostAsync<T>(string url, object body, CancellationToken ct)
    {
        using var resp = await SendAsync(HttpMethod.Post, url, body, ct);
        await EnsureSuccessAsync(resp, ct);
        return (await resp.Content.ReadFromJsonAsync<T>(cancellationToken: ct))!;
    }

    private async Task<T> PutAsync<T>(string url, object body, CancellationToken ct)
    {
        using var resp = await SendAsync(HttpMethod.Put, url, body, ct);
        await EnsureSuccessAsync(resp, ct);
        return (await resp.Content.ReadFromJsonAsync<T>(cancellationToken: ct))!;
    }

    private async Task<T> PatchAsync<T>(string url, object body, CancellationToken ct)
    {
        using var resp = await SendAsync(HttpMethod.Patch, url, body, ct);
        await EnsureSuccessAsync(resp, ct);
        return (await resp.Content.ReadFromJsonAsync<T>(cancellationToken: ct))!;
    }

    private async Task SendNoContentAsync(HttpMethod method, string url, object? body, CancellationToken ct)
    {
        using var resp = await SendAsync(method, url, body, ct);
        await EnsureSuccessAsync(resp, ct);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body, CancellationToken ct)
    {
        var req = new HttpRequestMessage(method, url);
        if (!string.IsNullOrEmpty(_accessToken))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        if (body is not null)
            req.Content = JsonContent.Create(body);

        var resp = await _http.SendAsync(req, ct);
        if (resp.StatusCode == HttpStatusCode.Unauthorized && await TryRefreshAsync(ct))
        {
            resp.Dispose();
            using var retryReq = new HttpRequestMessage(method, url);
            retryReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
            if (body is not null)
                retryReq.Content = JsonContent.Create(body);
            return await _http.SendAsync(retryReq, ct);
        }

        return resp;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        if (resp.IsSuccessStatusCode) return;
        string msg = $"HTTP {(int)resp.StatusCode}";
        try
        {
            var json = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("error", out var err))
                msg = err.GetString() ?? msg;
        }
        catch
        {
            // ignore
        }
        throw new HttpRequestException(msg, null, resp.StatusCode);
    }
}
