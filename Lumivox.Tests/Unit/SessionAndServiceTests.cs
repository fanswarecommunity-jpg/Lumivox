using System.IO;
using System.Net;
using System.Net.Http;
using Lumivox.Server.Data;
using Lumivox.Server.Services;
using Lumivox.Services;
using Lumivox.Shared.Enums;
using Lumivox.Shared.Models;
using Lumivox.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Lumivox.Tests.Unit;

public sealed class SessionAndServiceTests
{
    [Fact]
    public void SessionStore_SavesAndRestoresWithDpapi()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "lumivox-test-" + Guid.NewGuid());
        try
        {
            var store = new SessionStore(tempDir);
            var user = new UserDto(Guid.NewGuid(), "testuser", "Test User", "#8B5CFF", "Online", PresenceStatus.Online, true);
            var session = new StoredSession("acc-123", "ref-456", DateTimeOffset.UtcNow.AddHours(1), user, "https://lumivox.example.com");

            store.SaveSession(session);
            var loaded = store.LoadSession();

            Assert.NotNull(loaded);
            Assert.Equal("acc-123", loaded!.AccessToken);
            Assert.Equal("ref-456", loaded.RefreshToken);
            Assert.Equal("testuser", loaded.User.Username);

            store.ClearSession();
            Assert.Null(store.LoadSession());
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void JwtTokenService_CreatesTokenAndDeterministicHashes()
    {
        var opts = Options.Create(new JwtOptions
        {
            Issuer = "Lumivox.Test",
            Audience = "Lumivox.Client",
            SecretKey = "SUPER_SECRET_TEST_KEY_AT_LEAST_32_CHARS_LONG",
            AccessTokenMinutes = 30
        });
        var svc = new JwtTokenService(opts);
        var user = new AppUser { Id = Guid.NewGuid(), Username = "Lyra", Email = "lyra@lumivox.local" };

        var (token, exp) = svc.CreateAccessToken(user);
        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.True(exp > DateTimeOffset.UtcNow);

        var r1 = svc.CreateRefreshToken();
        var r2 = svc.CreateRefreshToken();
        Assert.NotEqual(r1, r2);
        Assert.Equal(svc.HashToken(r1), svc.HashToken(r1));
    }

    [Fact]
    public async Task GeminiService_DegradesGracefully_WhenApiKeyMissing()
    {
        var opts = Options.Create(new GeminiOptions { ApiKey = "", Model = "gemini-hydrogen" });
        using var http = new HttpClient();
        var gemini = new GeminiService(http, opts, NullLogger<GeminiService>.Instance);

        Assert.False(gemini.IsConfigured);
        Assert.Equal("gemini-hydrogen", gemini.ModelName);

        var summary = await gemini.SummarizeChannelAsync(Guid.NewGuid(), ["Lyra: Hello", "Juno: Hey"]);
        Assert.False(summary.Success);
        Assert.Contains("not configured", summary.ErrorMessage, StringComparison.OrdinalIgnoreCase);

        var chunks = new List<string>();
        await foreach (var c in gemini.StreamBotReplyAsync(Guid.NewGuid(), "@Lumi hi", []))
            chunks.Add(c);
        Assert.Empty(chunks);
    }

    [Fact]
    public async Task CreateServerViewModel_EmptyNameShowsToastWithoutCallingApi()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "lumivox-vm-" + Guid.NewGuid());
        try
        {
            var store = new SessionStore(tempDir);
            using var http = new HttpClient(new StubHandler(HttpStatusCode.OK));
            var api = new LumivoxApiClient(http, store);
            var toast = new ToastService();
            string? lastToast = null;
            toast.ToastRequested += msg => lastToast = msg;

            var vm = new CreateServerViewModel(api, toast);
            vm.ServerName = "   ";
            await vm.CreateCommand.ExecuteAsync(null);

            Assert.Equal("Pick a name first ✎", lastToast);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void DatabaseConfiguration_ResolvesPostgresUri_AndGeneratesPostgresSchema()
    {
        var uri = "postgresql://neon_user:super_secret_pw@ep-example.us-east-2.aws.neon.tech/lumivox?sslmode=require";
        var (provider, normalized) = DatabaseConfiguration.Resolve(uri);

        Assert.Equal(DatabaseProviderKind.PostgreSql, provider);
        Assert.Contains("Host=ep-example.us-east-2.aws.neon.tech", normalized);
        Assert.Contains("Database=lumivox", normalized);
        Assert.Contains("Username=neon_user", normalized);

        var sanitized = DatabaseConfiguration.SanitizeForLogging(uri);
        Assert.DoesNotContain("super_secret_pw", sanitized);
        Assert.Contains("ep-example.us-east-2.aws.neon.tech", sanitized);

        var optionsBuilder = new DbContextOptionsBuilder<LumivoxDbContext>();
        DatabaseConfiguration.ConfigureDbContext(optionsBuilder, uri);
        using var db = new LumivoxDbContext(optionsBuilder.Options);
        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", db.Database.ProviderName);

        var script = db.Database.GenerateCreateScript();
        Assert.Contains("timestamp with time zone", script);
        Assert.Contains("uuid", script);
        Assert.Contains("boolean", script);
    }

    [Fact]
    public void DatabaseConfiguration_DefaultsToSqlite_ForLocalDevelopment()
    {
        var (provider, normalized) = DatabaseConfiguration.Resolve("Data Source=local.db");
        Assert.Equal(DatabaseProviderKind.Sqlite, provider);
        Assert.Equal("Data Source=local.db", normalized);
    }

    private sealed class StubHandler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(status));
    }
}
