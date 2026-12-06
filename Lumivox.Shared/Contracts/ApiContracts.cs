using Lumivox.Shared.Enums;
using Lumivox.Shared.Models;

namespace Lumivox.Shared.Contracts;

public sealed record RegisterRequest(string Username, string Email, string Password, string? AccentHex = null);
public sealed record LoginRequest(string UsernameOrEmail, string Password);
public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset ExpiresAt,
    UserDto User);

public sealed record UpdateProfileRequest(
    string? DisplayName,
    string? StatusText,
    PresenceStatus? Presence,
    bool? AiOptIn,
    string? AccentHex);

public sealed record CreateServerRequest(string Name, string? Description = null, string? GradientStartHex = null, string? GradientEndHex = null);
public sealed record CreateChannelRequest(string Name, string Description, ChannelKind Kind);
public sealed record SendMessageRequest(string Content, List<Guid>? AttachmentIds = null);
public sealed record EditMessageRequest(string Content);
public sealed record ToggleReactionRequest(string Emoji);
public sealed record SendFriendRequestDto(string TargetUsername, string Note);
public sealed record ToggleAppRequest(bool IsEnabled);
public sealed record CreateEventRequest(string Title, string Description, DateTimeOffset StartsAt);
public sealed record UpdateRoleRequest(ServerRole Role);
public sealed record CreateInviteRequest(int ExpiryHours = 48);
public sealed record TranslateMessageRequest(string TargetLanguage);

public sealed record PagedMessagesResponse(
    IReadOnlyList<MessageDto> Items,
    bool HasMore,
    Guid? NextCursorId);

public sealed record AiStatusDto(
    bool Available,
    string ModelName,
    bool ServerEnabled,
    bool UserOptIn);

public sealed record ChannelSummaryResponse(
    string Summary,
    bool IsAiGenerated,
    string Model);

public sealed record SmartRepliesResponse(
    IReadOnlyList<string> Suggestions,
    bool IsAiGenerated);

public sealed record TranslationResponse(
    Guid MessageId,
    string TargetLanguage,
    string TranslatedText,
    bool IsAiGenerated);

public sealed record GifResultDto(
    string Id,
    string Title,
    string PreviewUrl,
    string MediaUrl);

public sealed record UserSettingsDto(
    string ThemeAccentHex,
    ThemeDensity Density,
    bool AllowDmsFromServerMembers,
    bool AiOptIn,
    bool DesktopNotifications,
    bool SoundEffects,
    bool ReduceMotion,
    string? PreferredInputDevice,
    string? PreferredOutputDevice,
    string PushToTalkKeybind,
    string LanguageCode,
    string ServerUrl);

public sealed record VoiceSignalDto(
    Guid ChannelId,
    Guid FromUserId,
    Guid? TargetUserId,
    string Kind,
    string Payload);

public sealed record IceServerDto(
    string Urls,
    string? Username = null,
    string? Credential = null);
