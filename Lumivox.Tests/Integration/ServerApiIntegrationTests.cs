using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Lumivox.Server.Data;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Lumivox.Tests.Integration;

public sealed class LumivoxWebFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"lumivox-int-{Guid.NewGuid()}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<LumivoxDbContext>));
            if (descriptor is not null) services.Remove(descriptor);

            services.AddDbContext<LumivoxDbContext>(opt => opt.UseSqlite($"Data Source={_dbPath}"));
        });
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch
        {
            // ignore file lock on cleanup
        }
    }
}

public sealed class ServerApiIntegrationTests(LumivoxWebFactory factory) : IClassFixture<LumivoxWebFactory>
{
    [Fact]
    public async Task Login_SendMessage_React_And_SignalR_WorksEndToEnd()
    {
        using var client = factory.CreateClient();

        // 1. Login with seeded user cryp3d
        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("cryp3d", "Lumivox123!"));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

        var auth = await loginResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        // 2. Fetch servers & channels
        var servers = await client.GetFromJsonAsync<List<ServerDto>>("/api/servers");
        Assert.NotNull(servers);
        Assert.Contains(servers!, s => s.Name == "Starlit Collective");

        var plaza = servers!.First(s => s.Name == "Starlit Collective").Channels.First(c => c.Name == "plaza");

        // 3. Connect SignalR Hub
        var hubConnection = new HubConnectionBuilder()
            .WithUrl(new Uri(client.BaseAddress!, "/hubs/lumivox"), opt =>
            {
                opt.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                opt.AccessTokenProvider = () => Task.FromResult<string?>(auth.AccessToken);
            })
            .Build();

        var receivedTcs = new TaskCompletionSource<MessageDto>();
        hubConnection.On<MessageDto>("MessageCreated", m => receivedTcs.TrySetResult(m));

        await hubConnection.StartAsync();
        await hubConnection.InvokeAsync("JoinChannel", plaza.Id);

        // 4. Send message via REST and verify real-time SignalR push
        var sendResp = await client.PostAsJsonAsync($"/api/channels/{plaza.Id}/messages", new SendMessageRequest("Integration test message 🚀"));
        Assert.Equal(HttpStatusCode.OK, sendResp.StatusCode);
        var sent = await sendResp.Content.ReadFromJsonAsync<MessageDto>();
        Assert.NotNull(sent);

        var pushed = await receivedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(sent!.Id, pushed.Id);
        Assert.Equal("Integration test message 🚀", pushed.Content);

        // 5. Toggle reaction
        var reactResp = await client.PostAsJsonAsync($"/api/channels/{plaza.Id}/messages/{sent.Id}/reactions", new ToggleReactionRequest("🔥"));
        Assert.Equal(HttpStatusCode.OK, reactResp.StatusCode);
        var reacted = await reactResp.Content.ReadFromJsonAsync<MessageDto>();
        Assert.Contains(reacted!.Reactions, r => r.Emoji == "🔥" && r.Count == 1);

        // 6. Search message
        var searchResults = await client.GetFromJsonAsync<List<MessageDto>>($"/api/channels/{plaza.Id}/messages/search?q=Integration");
        Assert.NotNull(searchResults);
        Assert.Contains(searchResults!, m => m.Id == sent.Id);

        await hubConnection.DisposeAsync();
    }

    [Fact]
    public async Task Register_And_AcceptKnock_CreatesFriendship()
    {
        using var client = factory.CreateClient();
        var uniqueUser = "nova_" + Guid.NewGuid().ToString("N")[..6];

        var regResp = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(uniqueUser, $"{uniqueUser}@lumivox.local", "Secret123!"));
        Assert.Equal(HttpStatusCode.OK, regResp.StatusCode);
        var auth = await regResp.Content.ReadFromJsonAsync<AuthResponse>();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        // Send knock to cryp3d
        var knockResp = await client.PostAsJsonAsync("/api/users/knocks", new SendFriendRequestDto("cryp3d", "Let's play!"));
        Assert.Equal(HttpStatusCode.OK, knockResp.StatusCode);
        var knock = await knockResp.Content.ReadFromJsonAsync<FriendRequestDto>();

        // Login as cryp3d and accept
        var crypLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("cryp3d", "Lumivox123!"));
        var crypAuth = await crypLogin.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", crypAuth!.AccessToken);

        var acceptResp = await client.PostAsync($"/api/users/knocks/{knock!.Id}/accept", null);
        Assert.Equal(HttpStatusCode.NoContent, acceptResp.StatusCode);

        var friends = await client.GetFromJsonAsync<List<UserDto>>("/api/users/friends");
        Assert.Contains(friends!, f => f.Username == uniqueUser);
    }
}
