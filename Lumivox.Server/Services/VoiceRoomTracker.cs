using System.Collections.Concurrent;
using Lumivox.Shared.Models;

namespace Lumivox.Server.Services;

public sealed class VoiceRoomTracker
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, VoiceParticipantDto>> _rooms = new();
    private readonly ConcurrentDictionary<string, (Guid ChannelId, Guid UserId)> _connections = new();

    public IReadOnlyList<VoiceParticipantDto> Join(Guid channelId, string connectionId, VoiceParticipantDto participant)
    {
        if (_connections.TryGetValue(connectionId, out var prev) && prev.ChannelId != channelId)
        {
            LeaveByConnection(connectionId);
        }

        var room = _rooms.GetOrAdd(channelId, _ => new ConcurrentDictionary<Guid, VoiceParticipantDto>());
        room[participant.UserId] = participant;
        _connections[connectionId] = (channelId, participant.UserId);
        return room.Values.ToList();
    }

    public (Guid ChannelId, Guid UserId, IReadOnlyList<VoiceParticipantDto> Remaining)? LeaveByConnection(string connectionId)
    {
        if (!_connections.TryRemove(connectionId, out var info))
            return null;

        if (_rooms.TryGetValue(info.ChannelId, out var room))
        {
            room.TryRemove(info.UserId, out _);
            return (info.ChannelId, info.UserId, room.Values.ToList());
        }

        return (info.ChannelId, info.UserId, []);
    }

    public IReadOnlyList<VoiceParticipantDto> Leave(Guid channelId, Guid userId, string connectionId)
    {
        _connections.TryRemove(connectionId, out _);
        if (_rooms.TryGetValue(channelId, out var room))
        {
            room.TryRemove(userId, out _);
            return room.Values.ToList();
        }
        return [];
    }

    public VoiceParticipantDto? UpdateState(Guid channelId, Guid userId, bool? isMuted, bool? isDeafened, bool? isSpeaking)
    {
        if (!_rooms.TryGetValue(channelId, out var room))
            return null;

        if (!room.TryGetValue(userId, out var current))
            return null;

        var updated = current with
        {
            IsMuted = isMuted ?? current.IsMuted,
            IsDeafened = isDeafened ?? current.IsDeafened,
            IsSpeaking = isSpeaking ?? current.IsSpeaking
        };
        room[userId] = updated;
        return updated;
    }

    public IReadOnlyList<VoiceParticipantDto> GetParticipants(Guid channelId)
    {
        return _rooms.TryGetValue(channelId, out var room) ? room.Values.ToList() : Array.Empty<VoiceParticipantDto>();
    }
}
