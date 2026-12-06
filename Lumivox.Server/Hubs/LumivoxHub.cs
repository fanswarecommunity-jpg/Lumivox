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
    IRbacService rbac,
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
        if (!await IsChannelMemberAsync(channelId))
            throw new HubException("Forbidden: not a member of this channel's server.");

        await Groups.AddToGroupAsync(Context.ConnectionId, ChannelGroup(channelId));
    }

    public async Task LeaveChannel(Guid channelId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, ChannelGroup(channelId));
    }

    public async Task JoinServerGroup(Guid serverId)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty || !await rbac.HasRoleAsync(serverId, userId, ServerRole.Member))
            throw new HubException("Forbidden: not a member of this server.");

        await Groups.AddToGroupAsync(Context.ConnectionId, ServerGroup(serverId));
    }

    public async Task SendTyping(Guid channelId, bool isTyping)
    {
        if (!await IsChannelMemberAsync(channelId))
            return;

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
        if (!await IsChannelMemberAsync(channelId))
            throw new HubException("Forbidden: not a member of this voice channel's server.");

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
        if (!await IsChannelMemberAsync(channelId))
            return;

        var userId = GetUserId();
        var updated = voiceTracker.UpdateState(channelId, userId, isMuted, isDeafened, isSpeaking);
        if (updated is not null)
        {
            await Clients.Group(VoiceGroup(channelId)).SendAsync("VoiceParticipantStateChanged", updated);
        }
    }

    public async Task SendVoiceSignal(VoiceSignalDto signal)
    {
        if (!await IsChannelMemberAsync(signal.ChannelId))
            throw new HubException("Forbidden: not a member of this voice channel's server.");

        var userId = GetUserId();
        if (userId == Guid.Empty)
            return;

        // Enforce server-verified sender identity so clients cannot spoof FromUserId
        var verified = signal with { FromUserId = userId };

        if (verified.TargetUserId.HasValue && verified.TargetUserId.Value != Guid.Empty)
        {
            await Clients.Group(UserGroup(verified.TargetUserId.Value)).SendAsync("ReceiveVoiceSignal", verified);
        }
        else
        {
            await Clients.OthersInGroup(VoiceGroup(verified.ChannelId)).SendAsync("ReceiveVoiceSignal", verified);
        }
    }

    private async Task<bool> IsChannelMemberAsync(Guid channelId)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return false;

        var channel = await db.Channels.AsNoTracking().FirstOrDefaultAsync(c => c.Id == channelId);
        if (channel is null) return false;

        return await rbac.HasRoleAsync(channel.ServerId, userId, ServerRole.Member);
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
