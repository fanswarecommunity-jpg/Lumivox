using System.Security.Claims;
using System.Text;
using Lumivox.Server.Data;
using Lumivox.Server.Hubs;
using Lumivox.Server.Services;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Enums;
using Lumivox.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Lumivox.Server.Controllers;

[Authorize]
[ApiController]
[Route("api/channels")]
public sealed class ChannelsController(
    LumivoxDbContext db,
    IRbacService rbac,
    IAiAssistant ai,
    IServiceScopeFactory scopeFactory,
    IHubContext<LumivoxHub> hubContext) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string CurrentUserName => User.FindFirstValue(ClaimTypes.Name) ?? "User";

    [HttpGet("{channelId:guid}/messages")]
    public async Task<ActionResult<PagedMessagesResponse>> GetMessages(
        Guid channelId,
        [FromQuery] Guid? beforeId = null,
        [FromQuery] int take = 40,
        CancellationToken ct = default)
    {
        var channel = await db.Channels.AsNoTracking().FirstOrDefaultAsync(c => c.Id == channelId, ct);
        if (channel is null) return NotFound();
        if (!await rbac.HasRoleAsync(channel.ServerId, CurrentUserId, ServerRole.Member, ct))
            return Forbid();

        take = Math.Clamp(take, 1, 100);
        IQueryable<MessageEntity> query = db.Messages
            .AsNoTracking()
            .Include(m => m.Author)
            .Include(m => m.Reactions)
            .Include(m => m.Attachments)
            .Where(m => m.ChannelId == channelId);

        if (beforeId.HasValue)
        {
            var pivot = await db.Messages.AsNoTracking().FirstOrDefaultAsync(m => m.Id == beforeId.Value, ct);
            if (pivot is not null)
                query = query.Where(m => m.CreatedAt < pivot.CreatedAt);
        }

        var raw = await query
            .OrderByDescending(m => m.CreatedAt)
            .Take(take + 1)
            .ToListAsync(ct);

        bool hasMore = raw.Count > take;
        var items = raw.Take(take).OrderBy(m => m.CreatedAt).Select(m => m.ToDto(CurrentUserId)).ToList();
        Guid? nextCursor = hasMore && items.Count > 0 ? items[0].Id : null;

        return Ok(new PagedMessagesResponse(items, hasMore, nextCursor));
    }

    [HttpGet("{channelId:guid}/messages/search")]
    public async Task<ActionResult<IReadOnlyList<MessageDto>>> SearchMessages(
        Guid channelId,
        [FromQuery] string q,
        CancellationToken ct = default)
    {
        var channel = await db.Channels.AsNoTracking().FirstOrDefaultAsync(c => c.Id == channelId, ct);
        if (channel is null) return NotFound();
        if (!await rbac.HasRoleAsync(channel.ServerId, CurrentUserId, ServerRole.Member, ct))
            return Forbid();

        if (string.IsNullOrWhiteSpace(q))
            return Ok(Array.Empty<MessageDto>());

        var term = q.Trim().ToLowerInvariant();
        var matches = await db.Messages
            .AsNoTracking()
            .Include(m => m.Author)
            .Include(m => m.Reactions)
            .Include(m => m.Attachments)
            .Where(m => m.ChannelId == channelId && m.Content.ToLower().Contains(term))
            .OrderByDescending(m => m.CreatedAt)
            .Take(30)
            .ToListAsync(ct);

        return Ok(matches.Select(m => m.ToDto(CurrentUserId)).ToList());
    }

    [HttpGet("{channelId:guid}/pins")]
    public async Task<ActionResult<IReadOnlyList<MessageDto>>> GetPinnedMessages(Guid channelId, CancellationToken ct)
    {
        var channel = await db.Channels.AsNoTracking().FirstOrDefaultAsync(c => c.Id == channelId, ct);
        if (channel is null) return NotFound();
        if (!await rbac.HasRoleAsync(channel.ServerId, CurrentUserId, ServerRole.Member, ct))
            return Forbid();

        var pins = await db.Messages
            .AsNoTracking()
            .Include(m => m.Author)
            .Include(m => m.Reactions)
            .Include(m => m.Attachments)
            .Where(m => m.ChannelId == channelId && m.IsPinned)
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(ct);

        return Ok(pins.Select(m => m.ToDto(CurrentUserId)).ToList());
    }

    [HttpPost("{channelId:guid}/messages")]
    public async Task<ActionResult<MessageDto>> SendMessage(Guid channelId, [FromBody] SendMessageRequest req, CancellationToken ct)
    {
        var channel = await db.Channels.Include(c => c.Server).FirstOrDefaultAsync(c => c.Id == channelId, ct);
        if (channel is null) return NotFound();
        if (!await rbac.HasRoleAsync(channel.ServerId, CurrentUserId, ServerRole.Member, ct))
            return Forbid();

        var content = req.Content.Trim();
        var hasAttachments = req.AttachmentIds is { Count: > 0 };
        if (string.IsNullOrWhiteSpace(content) && !hasAttachments)
            return BadRequest(new { error = "Message content or attachment is required." });

        var uid = CurrentUserId;
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct);
        if (user is null) return Unauthorized();

        var message = new MessageEntity
        {
            Id = Guid.NewGuid(),
            ChannelId = channelId,
            AuthorId = uid,
            Content = content,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Messages.Add(message);

        if (hasAttachments)
        {
            var attachments = await db.Attachments
                .Where(a => req.AttachmentIds!.Contains(a.Id) && a.UploaderId == uid)
                .ToListAsync(ct);
            foreach (var att in attachments)
                att.MessageId = message.Id;
            message.Attachments = attachments;
        }

        await db.SaveChangesAsync(ct);
        await db.Entry(message).Reference(m => m.Author).LoadAsync(ct);

        var dto = message.ToDto(uid);
        await hubContext.Clients.Group(LumivoxHub.ChannelGroup(channelId)).SendAsync("MessageCreated", dto, ct);

        // Trigger Guardian AI moderation classification if enabled + opted in (never auto-deletes)
        bool guardianEnabled = await db.AppIntegrations.AnyAsync(
            a => a.ServerId == channel.ServerId && a.Key == "guardian" && a.IsEnabled, ct);

        if (guardianEnabled && channel.Server.AiEnabled && user.AiOptIn && ai.IsConfigured && !string.IsNullOrWhiteSpace(content))
        {
            var mod = await ai.ClassifyModerationAsync(uid, content, ct);
            if (mod.Success && mod.Value is { ShouldFlag: true } cls)
            {
                message.IsFlagged = true;
                message.FlagReason = cls.Reason;
                await db.SaveChangesAsync(ct);
                await hubContext.Clients.Group(LumivoxHub.ChannelGroup(channelId))
                    .SendAsync("MessageUpdated", message.ToDto(uid), ct);
            }
        }

        // Trigger @Lumi streaming response if mentioned & opted in
        bool lumiEnabled = await db.AppIntegrations.AnyAsync(
            a => a.ServerId == channel.ServerId && a.Key == "lumi" && a.IsEnabled, ct);

        if (lumiEnabled && channel.Server.AiEnabled && user.AiOptIn &&
            content.Contains("@Lumi", StringComparison.OrdinalIgnoreCase))
        {
            _ = StreamLumiResponseAsync(channelId, uid, content);
        }

        return Ok(dto);
    }

    [HttpPatch("{channelId:guid}/messages/{messageId:guid}")]
    public async Task<ActionResult<MessageDto>> EditMessage(Guid channelId, Guid messageId, [FromBody] EditMessageRequest req, CancellationToken ct)
    {
        var msg = await db.Messages
            .Include(m => m.Author)
            .Include(m => m.Reactions)
            .Include(m => m.Attachments)
            .FirstOrDefaultAsync(m => m.Id == messageId && m.ChannelId == channelId, ct);

        if (msg is null) return NotFound();
        if (msg.AuthorId != CurrentUserId) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Content)) return BadRequest(new { error = "Content cannot be empty." });

        msg.Content = req.Content.Trim();
        msg.EditedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        var dto = msg.ToDto(CurrentUserId);
        await hubContext.Clients.Group(LumivoxHub.ChannelGroup(channelId)).SendAsync("MessageUpdated", dto, ct);
        return Ok(dto);
    }

    [HttpDelete("{channelId:guid}/messages/{messageId:guid}")]
    public async Task<IActionResult> DeleteMessage(Guid channelId, Guid messageId, CancellationToken ct)
    {
        var msg = await db.Messages.Include(m => m.Channel).FirstOrDefaultAsync(m => m.Id == messageId && m.ChannelId == channelId, ct);
        if (msg is null) return NotFound();

        bool isOwner = msg.AuthorId == CurrentUserId;
        bool isMod = await rbac.HasRoleAsync(msg.Channel.ServerId, CurrentUserId, ServerRole.Moderator, ct);
        if (!isOwner && !isMod) return Forbid();

        db.Messages.Remove(msg);
        await db.SaveChangesAsync(ct);

        if (!isOwner)
            await rbac.LogAuditAsync(msg.Channel.ServerId, CurrentUserId, CurrentUserName, "MessageDeleted", messageId.ToString(), "Moderator deletion", ct);

        await hubContext.Clients.Group(LumivoxHub.ChannelGroup(channelId)).SendAsync("MessageDeleted", channelId, messageId, ct);
        return NoContent();
    }

    [HttpPost("{channelId:guid}/messages/{messageId:guid}/pin")]
    public async Task<ActionResult<MessageDto>> TogglePin(Guid channelId, Guid messageId, CancellationToken ct)
    {
        var msg = await db.Messages
            .Include(m => m.Channel)
            .Include(m => m.Author)
            .Include(m => m.Reactions)
            .Include(m => m.Attachments)
            .FirstOrDefaultAsync(m => m.Id == messageId && m.ChannelId == channelId, ct);
        if (msg is null) return NotFound();

        if (!await rbac.HasRoleAsync(msg.Channel.ServerId, CurrentUserId, ServerRole.Moderator, ct))
            return Forbid();

        msg.IsPinned = !msg.IsPinned;
        await db.SaveChangesAsync(ct);
        await rbac.LogAuditAsync(msg.Channel.ServerId, CurrentUserId, CurrentUserName, msg.IsPinned ? "MessagePinned" : "MessageUnpinned", messageId.ToString(), msg.Channel.Name, ct);

        var dto = msg.ToDto(CurrentUserId);
        await hubContext.Clients.Group(LumivoxHub.ChannelGroup(channelId)).SendAsync("MessageUpdated", dto, ct);
        return Ok(dto);
    }

    [HttpPost("{channelId:guid}/messages/{messageId:guid}/reactions")]
    public async Task<ActionResult<MessageDto>> ToggleReaction(Guid channelId, Guid messageId, [FromBody] ToggleReactionRequest req, CancellationToken ct)
    {
        var msg = await db.Messages
            .Include(m => m.Channel)
            .Include(m => m.Author)
            .Include(m => m.Reactions)
            .Include(m => m.Attachments)
            .FirstOrDefaultAsync(m => m.Id == messageId && m.ChannelId == channelId, ct);
        if (msg is null) return NotFound();

        if (!await rbac.HasRoleAsync(msg.Channel.ServerId, CurrentUserId, ServerRole.Member, ct))
            return Forbid();

        var emoji = req.Emoji.Trim();
        if (string.IsNullOrWhiteSpace(emoji)) return BadRequest();

        var existing = msg.Reactions.FirstOrDefault(r => r.UserId == CurrentUserId && r.Emoji == emoji);
        if (existing is not null)
            db.MessageReactions.Remove(existing);
        else
            db.MessageReactions.Add(new MessageReactionEntity { Id = Guid.NewGuid(), MessageId = messageId, UserId = CurrentUserId, Emoji = emoji });

        await db.SaveChangesAsync(ct);
        await db.Entry(msg).Collection(m => m.Reactions).LoadAsync(ct);

        var dto = msg.ToDto(CurrentUserId);
        await hubContext.Clients.Group(LumivoxHub.ChannelGroup(channelId)).SendAsync("MessageUpdated", dto, ct);
        return Ok(dto);
    }

    [HttpPost("{channelId:guid}/messages/{messageId:guid}/dismiss-flag")]
    public async Task<ActionResult<MessageDto>> DismissFlag(Guid channelId, Guid messageId, CancellationToken ct)
    {
        var msg = await db.Messages
            .Include(m => m.Channel)
            .Include(m => m.Author)
            .Include(m => m.Reactions)
            .Include(m => m.Attachments)
            .FirstOrDefaultAsync(m => m.Id == messageId && m.ChannelId == channelId, ct);
        if (msg is null) return NotFound();

        if (!await rbac.HasRoleAsync(msg.Channel.ServerId, CurrentUserId, ServerRole.Moderator, ct))
            return Forbid();

        msg.IsFlagged = false;
        msg.FlagReason = null;
        await db.SaveChangesAsync(ct);
        await rbac.LogAuditAsync(msg.Channel.ServerId, CurrentUserId, CurrentUserName, "FlagDismissed", messageId.ToString(), "Moderator cleared Guardian flag", ct);

        var dto = msg.ToDto(CurrentUserId);
        await hubContext.Clients.Group(LumivoxHub.ChannelGroup(channelId)).SendAsync("MessageUpdated", dto, ct);
        return Ok(dto);
    }

    [HttpGet("{channelId:guid}/ai/status")]
    public async Task<ActionResult<AiStatusDto>> GetAiStatus(Guid channelId, CancellationToken ct)
    {
        var channel = await db.Channels.Include(c => c.Server).AsNoTracking().FirstOrDefaultAsync(c => c.Id == channelId, ct);
        if (channel is null) return NotFound();

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == CurrentUserId, ct);
        return Ok(new AiStatusDto(
            ai.IsConfigured,
            ai.ModelName,
            channel.Server.AiEnabled,
            user?.AiOptIn ?? false));
    }

    [HttpPost("{channelId:guid}/ai/summarize")]
    public async Task<ActionResult<ChannelSummaryResponse>> SummarizeChannel(Guid channelId, [FromQuery] int lastN = 30, CancellationToken ct = default)
    {
        var channel = await db.Channels.Include(c => c.Server).AsNoTracking().FirstOrDefaultAsync(c => c.Id == channelId, ct);
        if (channel is null) return NotFound();
        if (!await rbac.HasRoleAsync(channel.ServerId, CurrentUserId, ServerRole.Member, ct)) return Forbid();

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == CurrentUserId, ct);
        if (!channel.Server.AiEnabled || user is not { AiOptIn: true })
            return BadRequest(new { error = "AI features are opt-in and currently disabled for this user or server." });

        var msgs = await db.Messages.AsNoTracking()
            .Include(m => m.Author)
            .Where(m => m.ChannelId == channelId)
            .OrderByDescending(m => m.CreatedAt)
            .Take(Math.Clamp(lastN, 5, 60))
            .ToListAsync(ct);

        var lines = msgs.OrderBy(m => m.CreatedAt).Select(m => $"{m.Author.DisplayName}: {m.Content}").ToList();
        var result = await ai.SummarizeChannelAsync(CurrentUserId, lines, ct);
        if (!result.Success || result.Value is null)
            return StatusCode(503, new { error = result.ErrorMessage ?? "AI summarization unavailable." });

        return Ok(new ChannelSummaryResponse(result.Value, true, ai.ModelName));
    }

    [HttpPost("{channelId:guid}/ai/smart-replies")]
    public async Task<ActionResult<SmartRepliesResponse>> SuggestReplies(Guid channelId, CancellationToken ct)
    {
        var channel = await db.Channels.Include(c => c.Server).AsNoTracking().FirstOrDefaultAsync(c => c.Id == channelId, ct);
        if (channel is null) return NotFound();
        if (!await rbac.HasRoleAsync(channel.ServerId, CurrentUserId, ServerRole.Member, ct)) return Forbid();

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == CurrentUserId, ct);
        if (!channel.Server.AiEnabled || user is not { AiOptIn: true } || !ai.IsConfigured)
            return Ok(new SmartRepliesResponse([], true));

        var msgs = await db.Messages.AsNoTracking()
            .Include(m => m.Author)
            .Where(m => m.ChannelId == channelId)
            .OrderByDescending(m => m.CreatedAt)
            .Take(8)
            .ToListAsync(ct);

        var lines = msgs.OrderBy(m => m.CreatedAt).Select(m => $"{m.Author.DisplayName}: {m.Content}").ToList();
        var result = await ai.SuggestRepliesAsync(CurrentUserId, lines, ct);
        return Ok(new SmartRepliesResponse(result.Success && result.Value is not null ? result.Value : Array.Empty<string>(), true));
    }

    [HttpPost("{channelId:guid}/messages/{messageId:guid}/translate")]
    public async Task<ActionResult<TranslationResponse>> TranslateMessage(Guid channelId, Guid messageId, [FromBody] TranslateMessageRequest req, CancellationToken ct)
    {
        var msg = await db.Messages.Include(m => m.Channel).ThenInclude(c => c.Server)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == messageId && m.ChannelId == channelId, ct);
        if (msg is null) return NotFound();
        if (!await rbac.HasRoleAsync(msg.Channel.ServerId, CurrentUserId, ServerRole.Member, ct)) return Forbid();

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == CurrentUserId, ct);
        if (!msg.Channel.Server.AiEnabled || user is not { AiOptIn: true })
            return BadRequest(new { error = "AI translation requires opt-in enabled." });

        var result = await ai.TranslateMessageAsync(CurrentUserId, msg.Content, req.TargetLanguage, ct);
        if (!result.Success || result.Value is null)
            return StatusCode(503, new { error = result.ErrorMessage ?? "Translation unavailable." });

        return Ok(new TranslationResponse(messageId, req.TargetLanguage, result.Value, true));
    }

    private async Task StreamLumiResponseAsync(Guid channelId, Guid triggerUserId, string prompt)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var scopedDb = scope.ServiceProvider.GetRequiredService<LumivoxDbContext>();
            var scopedAi = scope.ServiceProvider.GetRequiredService<IAiAssistant>();
            var scopedHub = scope.ServiceProvider.GetRequiredService<IHubContext<LumivoxHub>>();

            if (!scopedAi.IsConfigured)
            {
                await scopedHub.Clients.Group(LumivoxHub.UserGroup(triggerUserId))
                    .SendAsync("AiUnavailable", "Gemini API key is not configured on the server.");
                return;
            }

            var recent = await scopedDb.Messages.AsNoTracking()
                .Include(m => m.Author)
                .Where(m => m.ChannelId == channelId)
                .OrderByDescending(m => m.CreatedAt)
                .Take(10)
                .ToListAsync();

            var contextLines = recent.OrderBy(m => m.CreatedAt)
                .Select(m => $"{m.Author.DisplayName}: {m.Content}")
                .ToList();

            var botMsg = new MessageEntity
            {
                Id = Guid.NewGuid(),
                ChannelId = channelId,
                AuthorId = SeedData.LumiId,
                Content = string.Empty,
                CreatedAt = DateTimeOffset.UtcNow,
                IsAiGenerated = true
            };
            scopedDb.Messages.Add(botMsg);
            await scopedDb.SaveChangesAsync();
            await scopedDb.Entry(botMsg).Reference(m => m.Author).LoadAsync();

            await scopedHub.Clients.Group(LumivoxHub.ChannelGroup(channelId))
                .SendAsync("TypingIndicator", channelId, SeedData.LumiId, "Lumi", true);
            await scopedHub.Clients.Group(LumivoxHub.ChannelGroup(channelId))
                .SendAsync("MessageCreated", botMsg.ToDto(triggerUserId));

            var sb = new StringBuilder();
            await foreach (var chunk in scopedAi.StreamBotReplyAsync(triggerUserId, prompt, contextLines))
            {
                sb.Append(chunk);
                await scopedHub.Clients.Group(LumivoxHub.ChannelGroup(channelId))
                    .SendAsync("MessageChunkReceived", channelId, botMsg.Id, sb.ToString(), false);
            }

            botMsg.Content = sb.Length > 0
                ? sb.ToString()
                : "I couldn't reach Gemini Hydrogen right now. Please try again in a moment.";
            await scopedDb.SaveChangesAsync();

            await scopedHub.Clients.Group(LumivoxHub.ChannelGroup(channelId))
                .SendAsync("MessageChunkReceived", channelId, botMsg.Id, botMsg.Content, true);
            await scopedHub.Clients.Group(LumivoxHub.ChannelGroup(channelId))
                .SendAsync("TypingIndicator", channelId, SeedData.LumiId, "Lumi", false);
        }
        catch (Exception ex)
        {
            using var errScope = scopeFactory.CreateScope();
            errScope.ServiceProvider.GetService<ILogger<ChannelsController>>()
                ?.LogError(ex, "Unhandled error streaming @Lumi response in channel {ChannelId}", channelId);
        }
    }
}
