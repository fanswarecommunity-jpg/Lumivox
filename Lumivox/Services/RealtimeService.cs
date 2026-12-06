using Lumivox.Shared.Contracts;
using Lumivox.Shared.Enums;
using Lumivox.Shared.Models;
using Microsoft.AspNetCore.SignalR.Client;

namespace Lumivox.Services;

public sealed class RealtimeService : IAsyncDisposable
{
    private HubConnection? _connection;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;

    public event Action<HubConnectionState>? ConnectionStateChanged;
    public event Action<MessageDto>? MessageCreated;
    public event Action<MessageDto>? MessageUpdated;
    public event Action<Guid, Guid>? MessageDeleted;
    public event Action<Guid, Guid, string, bool>? MessageChunkReceived;
    public event Action<Guid, Guid, string, bool>? TypingIndicator;
    public event Action<Guid, PresenceStatus, string>? PresenceChanged;
    public event Action<FriendRequestDto>? KnockReceived;
    public event Action<Guid>? FriendRequestAccepted;
    public event Action<Guid, List<VoiceParticipantDto>>? VoiceParticipantsUpdated;
    public event Action<VoiceParticipantDto>? VoiceParticipantStateChanged;
    public event Action<VoiceSignalDto>? ReceiveVoiceSignal;
    public event Action<AppIntegrationDto>? AppIntegrationUpdated;
    public event Action<string>? AiUnavailable;

    public async Task ConnectAsync(string baseUrl, Func<string?> tokenProvider, CancellationToken ct = default)
    {
        await DisconnectAsync();

        var hubUrl = $"{baseUrl.TrimEnd('/')}/hubs/lumivox";
        _connection = new HubConnectionBuilder()
            .WithUrl(hubUrl, opt =>
            {
                opt.AccessTokenProvider = () => Task.FromResult(tokenProvider());
            })
            .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)])
            .Build();

        _connection.Reconnecting += _ =>
        {
            ConnectionStateChanged?.Invoke(HubConnectionState.Reconnecting);
            return Task.CompletedTask;
        };
        _connection.Reconnected += _ =>
        {
            ConnectionStateChanged?.Invoke(HubConnectionState.Connected);
            return Task.CompletedTask;
        };
        _connection.Closed += _ =>
        {
            ConnectionStateChanged?.Invoke(HubConnectionState.Disconnected);
            return Task.CompletedTask;
        };

        _connection.On<MessageDto>("MessageCreated", m => MessageCreated?.Invoke(m));
        _connection.On<MessageDto>("MessageUpdated", m => MessageUpdated?.Invoke(m));
        _connection.On<Guid, Guid>("MessageDeleted", (cid, mid) => MessageDeleted?.Invoke(cid, mid));
        _connection.On<Guid, Guid, string, bool>("MessageChunkReceived", (cid, mid, text, done) => MessageChunkReceived?.Invoke(cid, mid, text, done));
        _connection.On<Guid, Guid, string, bool>("TypingIndicator", (cid, uid, name, typing) => TypingIndicator?.Invoke(cid, uid, name, typing));
        _connection.On<Guid, PresenceStatus, string>("PresenceChanged", (uid, p, st) => PresenceChanged?.Invoke(uid, p, st));
        _connection.On<FriendRequestDto>("KnockReceived", fr => KnockReceived?.Invoke(fr));
        _connection.On<Guid>("FriendRequestAccepted", uid => FriendRequestAccepted?.Invoke(uid));
        _connection.On<Guid, List<VoiceParticipantDto>>("VoiceParticipantsUpdated", (cid, list) => VoiceParticipantsUpdated?.Invoke(cid, list));
        _connection.On<VoiceParticipantDto>("VoiceParticipantStateChanged", p => VoiceParticipantStateChanged?.Invoke(p));
        _connection.On<VoiceSignalDto>("ReceiveVoiceSignal", sig => ReceiveVoiceSignal?.Invoke(sig));
        _connection.On<AppIntegrationDto>("AppIntegrationUpdated", app => AppIntegrationUpdated?.Invoke(app));
        _connection.On<string>("AiUnavailable", msg => AiUnavailable?.Invoke(msg));

        await _connection.StartAsync(ct);
        ConnectionStateChanged?.Invoke(_connection.State);
    }

    public async Task DisconnectAsync()
    {
        if (_connection is not null)
        {
            try
            {
                await _connection.DisposeAsync();
            }
            catch
            {
                // ignore
            }
            _connection = null;
            ConnectionStateChanged?.Invoke(HubConnectionState.Disconnected);
        }
    }

    public Task JoinChannelAsync(Guid channelId, CancellationToken ct = default)
        => IsConnected ? _connection!.InvokeAsync("JoinChannel", channelId, ct) : Task.CompletedTask;

    public Task LeaveChannelAsync(Guid channelId, CancellationToken ct = default)
        => IsConnected ? _connection!.InvokeAsync("LeaveChannel", channelId, ct) : Task.CompletedTask;

    public Task SendTypingAsync(Guid channelId, bool isTyping, CancellationToken ct = default)
        => IsConnected ? _connection!.InvokeAsync("SendTyping", channelId, isTyping, ct) : Task.CompletedTask;

    public Task JoinVoiceAsync(Guid channelId, CancellationToken ct = default)
        => IsConnected ? _connection!.InvokeAsync("JoinVoice", channelId, ct) : Task.CompletedTask;

    public Task LeaveVoiceAsync(Guid channelId, CancellationToken ct = default)
        => IsConnected ? _connection!.InvokeAsync("LeaveVoice", channelId, ct) : Task.CompletedTask;

    public Task UpdateVoiceStateAsync(Guid channelId, bool? muted, bool? deafened, bool? speaking, CancellationToken ct = default)
        => IsConnected ? _connection!.InvokeAsync("UpdateVoiceState", channelId, muted, deafened, speaking, ct) : Task.CompletedTask;

    public Task SendVoiceSignalAsync(VoiceSignalDto signal, CancellationToken ct = default)
        => IsConnected ? _connection!.InvokeAsync("SendVoiceSignal", signal, ct) : Task.CompletedTask;

    public async ValueTask DisposeAsync() => await DisconnectAsync();
}
