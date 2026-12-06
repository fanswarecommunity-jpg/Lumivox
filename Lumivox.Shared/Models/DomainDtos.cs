using Lumivox.Shared.Enums;

namespace Lumivox.Shared.Models;

public sealed record UserDto(
    Guid Id,
    string Username,
    string DisplayName,
    string AccentHex,
    string StatusText,
    PresenceStatus Presence,
    bool AiOptIn,
    bool IsBot = false);

public sealed record MemberDto(
    Guid UserId,
    Guid ServerId,
    string Username,
    string DisplayName,
    string AccentHex,
    string StatusText,
    PresenceStatus Presence,
    ServerRole Role,
    bool IsBot = false);

public sealed record ServerDto(
    Guid Id,
    string Name,
    string ShortGlyph,
    string GradientStartHex,
    string GradientEndHex,
    string Description,
    bool IsJoined,
    bool AiEnabled,
    int OnlineCount,
    int UnreadCount,
    List<ChannelDto> Channels);

public sealed record ChannelDto(
    Guid Id,
    Guid ServerId,
    string Name,
    string Description,
    ChannelKind Kind,
    int UnreadCount,
    int SortOrder);

public sealed record ReactionDto(
    string Emoji,
    int Count,
    bool ReactedByMe);

public sealed record AttachmentDto(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Url,
    bool IsImage);

public sealed record MessageDto(
    Guid Id,
    Guid ChannelId,
    Guid AuthorId,
    string AuthorName,
    string AuthorHex,
    string Content,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt,
    bool IsPinned,
    bool IsAiGenerated,
    bool IsFlagged,
    string? FlagReason,
    List<ReactionDto> Reactions,
    List<AttachmentDto> Attachments);

public sealed record FriendRequestDto(
    Guid Id,
    Guid FromUserId,
    string FromUsername,
    string FromHex,
    string Note,
    FriendRequestStatus Status,
    DateTimeOffset CreatedAt);

public sealed record AppIntegrationDto(
    Guid Id,
    Guid ServerId,
    string Key,
    string Name,
    string Description,
    string Glyph,
    string GradientStartHex,
    string GradientEndHex,
    bool IsEnabled);

public sealed record EventItemDto(
    Guid Id,
    Guid ServerId,
    string MonthLabel,
    string DayLabel,
    string Title,
    string Description,
    DateTimeOffset StartsAt,
    bool IsInterested,
    int InterestedCount);

public sealed record VoiceParticipantDto(
    Guid UserId,
    Guid ChannelId,
    string Username,
    string AccentHex,
    bool IsMuted,
    bool IsDeafened,
    bool IsSpeaking);

public sealed record InviteDto(
    Guid Id,
    Guid ServerId,
    string ServerName,
    string Code,
    DateTimeOffset ExpiresAt,
    int Uses);

public sealed record AuditLogDto(
    Guid Id,
    Guid ServerId,
    string ActorName,
    string Action,
    string Target,
    string Details,
    DateTimeOffset CreatedAt);
