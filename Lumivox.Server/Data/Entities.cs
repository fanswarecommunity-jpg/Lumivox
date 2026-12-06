using Lumivox.Shared.Enums;

namespace Lumivox.Server.Data;

public sealed class AppUser
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string AccentHex { get; set; } = "#8B5CFF";
    public string StatusText { get; set; } = string.Empty;
    public PresenceStatus Presence { get; set; } = PresenceStatus.Online;
    public bool AiOptIn { get; set; } = true;
    public bool IsBot { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<ServerMemberEntity> Memberships { get; set; } = [];
    public List<RefreshTokenEntity> RefreshTokens { get; set; } = [];
    public UserSettingsEntity? Settings { get; set; }
}

public sealed class RefreshTokenEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ServerEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ShortGlyph { get; set; } = "L";
    public string GradientStartHex { get; set; } = "#29D3C5";
    public string GradientEndHex { get; set; } = "#1B8E9A";
    public string Description { get; set; } = string.Empty;
    public bool IsDiscoverable { get; set; } = true;
    public bool AiEnabled { get; set; } = true;
    public Guid OwnerId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<ServerMemberEntity> Members { get; set; } = [];
    public List<ChannelEntity> Channels { get; set; } = [];
    public List<AppIntegrationEntity> Apps { get; set; } = [];
    public List<EventItemEntity> Events { get; set; } = [];
    public List<InviteEntity> Invites { get; set; } = [];
    public List<AuditLogEntity> AuditLogs { get; set; } = [];
}

public sealed class ServerMemberEntity
{
    public Guid Id { get; set; }
    public Guid ServerId { get; set; }
    public ServerEntity Server { get; set; } = null!;
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public ServerRole Role { get; set; } = ServerRole.Member;
    public DateTimeOffset JoinedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ChannelEntity
{
    public Guid Id { get; set; }
    public Guid ServerId { get; set; }
    public ServerEntity Server { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ChannelKind Kind { get; set; } = ChannelKind.Text;
    public int SortOrder { get; set; }

    public List<MessageEntity> Messages { get; set; } = [];
}

public sealed class MessageEntity
{
    public Guid Id { get; set; }
    public Guid ChannelId { get; set; }
    public ChannelEntity Channel { get; set; } = null!;
    public Guid AuthorId { get; set; }
    public AppUser Author { get; set; } = null!;
    public string Content { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EditedAt { get; set; }
    public bool IsPinned { get; set; }
    public bool IsAiGenerated { get; set; }
    public bool IsFlagged { get; set; }
    public string? FlagReason { get; set; }

    public List<MessageReactionEntity> Reactions { get; set; } = [];
    public List<AttachmentEntity> Attachments { get; set; } = [];
}

public sealed class MessageReactionEntity
{
    public Guid Id { get; set; }
    public Guid MessageId { get; set; }
    public MessageEntity Message { get; set; } = null!;
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string Emoji { get; set; } = string.Empty;
}

public sealed class AttachmentEntity
{
    public Guid Id { get; set; }
    public Guid? MessageId { get; set; }
    public MessageEntity? Message { get; set; }
    public Guid UploaderId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long SizeBytes { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class FriendshipEntity
{
    public Guid Id { get; set; }
    public Guid UserAId { get; set; }
    public AppUser UserA { get; set; } = null!;
    public Guid UserBId { get; set; }
    public AppUser UserB { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class FriendRequestEntity
{
    public Guid Id { get; set; }
    public Guid FromUserId { get; set; }
    public AppUser FromUser { get; set; } = null!;
    public Guid ToUserId { get; set; }
    public AppUser ToUser { get; set; } = null!;
    public string Note { get; set; } = string.Empty;
    public FriendRequestStatus Status { get; set; } = FriendRequestStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AppIntegrationEntity
{
    public Guid Id { get; set; }
    public Guid ServerId { get; set; }
    public ServerEntity Server { get; set; } = null!;
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Glyph { get; set; } = "🔌";
    public string GradientStartHex { get; set; } = "#8B5CFF";
    public string GradientEndHex { get; set; } = "#4F7CFF";
    public bool IsEnabled { get; set; }
}

public sealed class EventItemEntity
{
    public Guid Id { get; set; }
    public Guid ServerId { get; set; }
    public ServerEntity Server { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTimeOffset StartsAt { get; set; }

    public List<EventInterestEntity> Interests { get; set; } = [];
}

public sealed class EventInterestEntity
{
    public Guid Id { get; set; }
    public Guid EventItemId { get; set; }
    public EventItemEntity EventItem { get; set; } = null!;
    public Guid UserId { get; set; }
}

public sealed class InviteEntity
{
    public Guid Id { get; set; }
    public Guid ServerId { get; set; }
    public ServerEntity Server { get; set; } = null!;
    public string Code { get; set; } = string.Empty;
    public Guid CreatedById { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public int Uses { get; set; }
}

public sealed class AuditLogEntity
{
    public Guid Id { get; set; }
    public Guid ServerId { get; set; }
    public ServerEntity Server { get; set; } = null!;
    public Guid ActorUserId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class UserSettingsEntity
{
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public string ThemeAccentHex { get; set; } = "#8B5CFF";
    public ThemeDensity Density { get; set; } = ThemeDensity.Comfortable;
    public bool AllowDmsFromServerMembers { get; set; } = true;
    public bool AiOptIn { get; set; } = true;
    public bool DesktopNotifications { get; set; } = true;
    public bool SoundEffects { get; set; } = true;
    public bool ReduceMotion { get; set; }
    public string? PreferredInputDevice { get; set; }
    public string? PreferredOutputDevice { get; set; }
    public string PushToTalkKeybind { get; set; } = "Ctrl+Shift+M";
    public string LanguageCode { get; set; } = "en-US";
}
