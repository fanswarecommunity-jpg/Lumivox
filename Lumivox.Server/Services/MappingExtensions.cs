using Lumivox.Server.Data;
using Lumivox.Shared.Models;

namespace Lumivox.Server.Services;

public static class MappingExtensions
{
    public static UserDto ToDto(this AppUser u) =>
        new(u.Id, u.Username, u.DisplayName, u.AccentHex, u.StatusText, u.Presence, u.AiOptIn, u.IsBot);

    public static ChannelDto ToDto(this ChannelEntity c, int unreadCount = 0) =>
        new(c.Id, c.ServerId, c.Name, c.Description, c.Kind, unreadCount, c.SortOrder);

    public static MessageDto ToDto(this MessageEntity m, Guid currentUserId)
    {
        var reactions = m.Reactions
            .GroupBy(r => r.Emoji)
            .Select(g => new ReactionDto(g.Key, g.Count(), g.Any(x => x.UserId == currentUserId)))
            .ToList();

        var attachments = m.Attachments
            .Select(a => new AttachmentDto(
                a.Id,
                a.FileName,
                a.ContentType,
                a.SizeBytes,
                $"/api/attachments/{a.Id}",
                a.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        return new MessageDto(
            m.Id,
            m.ChannelId,
            m.AuthorId,
            m.Author?.DisplayName ?? "Unknown",
            m.Author?.AccentHex ?? "#8B5CFF",
            m.Content,
            m.CreatedAt,
            m.EditedAt,
            m.IsPinned,
            m.IsAiGenerated,
            m.IsFlagged,
            m.FlagReason,
            reactions,
            attachments);
    }

    public static AppIntegrationDto ToDto(this AppIntegrationEntity a) =>
        new(a.Id, a.ServerId, a.Key, a.Name, a.Description, a.Glyph, a.GradientStartHex, a.GradientEndHex, a.IsEnabled);

    public static EventItemDto ToDto(this EventItemEntity ev, Guid currentUserId) =>
        new(
            ev.Id,
            ev.ServerId,
            ev.StartsAt.ToString("MMM").ToUpperInvariant(),
            ev.StartsAt.ToString("dd"),
            ev.Title,
            ev.Description,
            ev.StartsAt,
            ev.Interests.Any(i => i.UserId == currentUserId),
            ev.Interests.Count);
}
