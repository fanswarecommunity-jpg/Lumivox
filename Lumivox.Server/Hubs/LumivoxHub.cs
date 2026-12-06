using System.Security.Claims;
using Lumivox.Server.Data;
using Lumivox.Server.Services;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Enums;
using Lumivox.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Lumivox.Server.Hubs;

[Authorize]
public sealed class LumivoxHub(
    LumivoxDbContext db,
    VoiceRoomTracker voiceTracker,
    ILogger<LumivoxHub> logger) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        if (userId != Guid.Empty)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));

            var serverIds = await db.ServerMembers
                .Where(m => m.UserId == userId)
                .Select(m => m.ServerId)
                .ToListAsync();

            foreach (var sid in serverIds)
                await Groups.AddToGroupAsync(Context.ConnectionId, ServerGroup(sid));

            var user = await db.Users.FindAsync(userId);
            if (user is not null && user.Presence == PresenceStatus.Offline)
            {
                user.Presence = PresenceStatus.Online;
                await db.SaveChangesAsync();
                await Clients.All.SendAsync("PresenceChanged", user.Id, PresenceStatus.Online, user.StatusText);
            }
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var left = voiceTracker.LeaveByConnection(Context.ConnectionId);
        if (left is not null)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, VoiceGroup(left.Value.ChannelId));
            await Clients.Group(VoiceGroup(left.Value.ChannelId))
                .SendAsync("VoiceParticipantsUpdated", left.Value.ChannelId, left.Value.Remaining);
        }

        var userId = GetUserId();
        if (userId != Guid.Empty)
        {
            var user = await db.Users.FindAsync(userId);
            if (user is not null)
            {
                user.Presence = PresenceStatus.Offline;
                await db.SaveChangesAsync();
                await Clients.All.SendAsync("PresenceChanged", user.Id, PresenceStatus.Offline, user.StatusText);
            }
        }

        if (exception is not null)
            logger.LogWarning(exception, "SignalR client disconnected with error");

        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinChannel(Guid channelId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, ChannelGroup(channelId));
    }

    public async Task LeaveChannel(Guid channelId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, ChannelGroup(channelId));
    }

    public async Task JoinServerGroup(Guid serverId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, ServerGroup(serverId));
    }

    public async Task SendTyping(Guid channelId, bool isTyping)
    {
        var userId = GetUserId();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return;

        await Clients.OthersInGroup(ChannelGroup(channelId))
            .SendAsync("TypingIndicator", channelId, user.Id, user.DisplayName, isTyping);
    }

    public async Task UpdatePresence(PresenceStatus presence, string? statusText)
    {
        var userId = GetUserId();
        var user = await db.Users.FindAsync(userId);
        if (user is null) return;

        user.Presence = presence;
        if (statusText is not null)
            user.StatusText = statusText;
        await db.SaveChangesAsync();

        await Clients.All.SendAsync("PresenceChanged", user.Id, user.Presence, user.StatusText);
    }

    public async Task JoinVoice(Guid channelId)
    {
        var userId = GetUserId();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return;

        await Groups.AddToGroupAsync(Context.ConnectionId, VoiceGroup(channelId));
        var participant = new VoiceParticipantDto(user.Id, channelId, user.DisplayName, user.AccentHex, false, false, false);
        var list = voiceTracker.Join(channelId, Context.ConnectionId, participant);

        await Clients.Group(VoiceGroup(channelId)).SendAsync("VoiceParticipantsUpdated", channelId, list);
    }

    public async Task LeaveVoice(Guid channelId)
    {
        var userId = GetUserId();
        var list = voiceTracker.Leave(channelId, userId, Context.ConnectionId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, VoiceGroup(channelId));
        await Clients.Group(VoiceGroup(channelId)).SendAsync("VoiceParticipantsUpdated", channelId, list);
    }

    public async Task UpdateVoiceState(Guid channelId, bool? isMuted, bool? isDeafened, bool? isSpeaking)
    {
        var userId = GetUserId();
        var updated = voiceTracker.UpdateState(channelId, userId, isMuted, isDeafened, isSpeaking);
        if (updated is not null)
        {
            await Clients.Group(VoiceGroup(channelId)).SendAsync("VoiceParticipantStateChanged", updated);
        }
    }

    public async Task SendVoiceSignal(VoiceSignalDto signal)
    {
        if (signal.TargetUserId.HasValue)
        {
            await Clients.Group(UserGroup(signal.TargetUserId.Value)).SendAsync("ReceiveVoiceSignal", signal);
        }
        else
        {
            await Clients.OthersInGroup(VoiceGroup(signal.ChannelId)).SendAsync("ReceiveVoiceSignal", signal);
        }
    }

    private Guid GetUserId()
    {
        var raw = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id) ? id : Guid.Empty;
    }

    public static string ChannelGroup(Guid channelId) => $"channel:{channelId}";
    public static string ServerGroup(Guid serverId) => $"server:{serverId}";
    public static string VoiceGroup(Guid channelId) => $"voice:{channelId}";
    public static string UserGroup(Guid userId) => $"user:{userId}";
}
