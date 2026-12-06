using System.Security.Claims;
using System.Security.Cryptography;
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
[Route("api/servers")]
public sealed class ServersController(
    LumivoxDbContext db,
    IRbacService rbac,
    IHubContext<LumivoxHub> hubContext) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string CurrentUserName => User.FindFirstValue(ClaimTypes.Name) ?? "User";

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ServerDto>>> GetMyServers(CancellationToken ct)
    {
        var uid = CurrentUserId;
        var servers = await db.Servers
            .AsNoTracking()
            .Include(s => s.Channels)
            .Include(s => s.Members).ThenInclude(m => m.User)
            .Where(s => s.Members.Any(m => m.UserId == uid))
            .OrderBy(s => s.CreatedAt)
            .ToListAsync(ct);

        var dtos = servers.Select(s => new ServerDto(
            s.Id,
            s.Name,
            s.ShortGlyph,
            s.GradientStartHex,
            s.GradientEndHex,
            s.Description,
            true,
            s.AiEnabled,
            s.Members.Count(m => m.User.Presence != PresenceStatus.Offline),
            0,
            s.Channels.OrderBy(c => c.SortOrder).Select(c => c.ToDto()).ToList())).ToList();

        return Ok(dtos);
    }

    [HttpGet("explore")]
    public async Task<ActionResult<IReadOnlyList<ServerDto>>> ExploreServers(CancellationToken ct)
    {
        var uid = CurrentUserId;
        var servers = await db.Servers
            .AsNoTracking()
            .Include(s => s.Channels)
            .Include(s => s.Members).ThenInclude(m => m.User)
            .Where(s => s.IsDiscoverable)
            .OrderBy(s => s.Name)
            .ToListAsync(ct);

        var dtos = servers.Select(s => new ServerDto(
            s.Id,
            s.Name,
            s.ShortGlyph,
            s.GradientStartHex,
            s.GradientEndHex,
            s.Description,
            s.Members.Any(m => m.UserId == uid),
            s.AiEnabled,
            s.Members.Count(m => m.User.Presence != PresenceStatus.Offline),
            0,
            s.Channels.OrderBy(c => c.SortOrder).Select(c => c.ToDto()).ToList())).ToList();

        return Ok(dtos);
    }

    [HttpPost]
    public async Task<ActionResult<ServerDto>> CreateServer([FromBody] CreateServerRequest req, CancellationToken ct)
    {
        var name = req.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return BadRequest(new { error = "Server name is required." });

        var uid = CurrentUserId;
        var serverId = Guid.NewGuid();
        var server = new ServerEntity
        {
            Id = serverId,
            Name = name,
            ShortGlyph = name[..1].ToUpperInvariant(),
            GradientStartHex = string.IsNullOrWhiteSpace(req.GradientStartHex) ? "#8B5CFF" : req.GradientStartHex,
            GradientEndHex = string.IsNullOrWhiteSpace(req.GradientEndHex) ? "#4F7CFF" : req.GradientEndHex,
            Description = string.IsNullOrWhiteSpace(req.Description) ? $"Welcome to {name}." : req.Description.Trim(),
            IsDiscoverable = true,
            AiEnabled = true,
            OwnerId = uid,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var plaza = new ChannelEntity { Id = Guid.NewGuid(), ServerId = serverId, Name = "plaza", Description = $"Welcome to {name}!", Kind = ChannelKind.Text, SortOrder = 0 };
        var beacon = new ChannelEntity { Id = Guid.NewGuid(), ServerId = serverId, Name = "beacon", Description = "Announcements and updates.", Kind = ChannelKind.Text, SortOrder = 1 };
        var lounge = new ChannelEntity { Id = Guid.NewGuid(), ServerId = serverId, Name = "Voice Lounge", Description = "Voice lounge", Kind = ChannelKind.Voice, SortOrder = 2 };

        db.Servers.Add(server);
        db.ServerMembers.Add(new ServerMemberEntity { Id = Guid.NewGuid(), ServerId = serverId, UserId = uid, Role = ServerRole.Owner, JoinedAt = DateTimeOffset.UtcNow });
        db.Channels.AddRange(plaza, beacon, lounge);
        db.AppIntegrations.AddRange(
            new AppIntegrationEntity { Id = Guid.NewGuid(), ServerId = serverId, Key = "guardian", Name = "Guardian", Description = "Auto-moderation and spam shield.", Glyph = "🛡", GradientStartHex = "#FF5C7A", GradientEndHex = "#C2375A", IsEnabled = true },
            new AppIntegrationEntity { Id = Guid.NewGuid(), ServerId = serverId, Key = "lumi", Name = "Lumi", Description = "Gemini Hydrogen assistant (@Lumi, summaries, translation).", Glyph = "✦", GradientStartHex = "#29D3C5", GradientEndHex = "#8B5CFF", IsEnabled = true }
        );

        await db.SaveChangesAsync(ct);

        var dto = new ServerDto(
            server.Id,
            server.Name,
            server.ShortGlyph,
            server.GradientStartHex,
            server.GradientEndHex,
            server.Description,
            true,
            server.AiEnabled,
            1,
            0,
            [plaza.ToDto(), beacon.ToDto(), lounge.ToDto()]);

        return CreatedAtAction(nameof(GetMyServers), dto);
    }

    [HttpPost("{serverId:guid}/join")]
    public async Task<ActionResult<ServerDto>> JoinServer(Guid serverId, CancellationToken ct)
    {
        var uid = CurrentUserId;
        var server = await db.Servers
            .Include(s => s.Channels)
            .Include(s => s.Members).ThenInclude(m => m.User)
            .FirstOrDefaultAsync(s => s.Id == serverId, ct);
        if (server is null) return NotFound();

        if (!server.Members.Any(m => m.UserId == uid))
        {
            db.ServerMembers.Add(new ServerMemberEntity
            {
                Id = Guid.NewGuid(),
                ServerId = serverId,
                UserId = uid,
                Role = ServerRole.Member,
                JoinedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }

        return Ok(new ServerDto(
            server.Id,
            server.Name,
            server.ShortGlyph,
            server.GradientStartHex,
            server.GradientEndHex,
            server.Description,
            true,
            server.AiEnabled,
            server.Members.Count(m => m.User.Presence != PresenceStatus.Offline) + 1,
            0,
            server.Channels.OrderBy(c => c.SortOrder).Select(c => c.ToDto()).ToList()));
    }

    [HttpGet("{serverId:guid}/members")]
    public async Task<ActionResult<IReadOnlyList<MemberDto>>> GetMembers(Guid serverId, CancellationToken ct)
    {
        if (!await rbac.HasRoleAsync(serverId, CurrentUserId, ServerRole.Member, ct))
            return Forbid();

        var members = await db.ServerMembers
            .AsNoTracking()
            .Include(m => m.User)
            .Where(m => m.ServerId == serverId)
            .OrderByDescending(m => m.User.Presence != PresenceStatus.Offline)
            .ThenByDescending(m => m.Role)
            .ThenBy(m => m.User.DisplayName)
            .Select(m => new MemberDto(
                m.UserId,
                m.ServerId,
                m.User.Username,
                m.User.DisplayName,
                m.User.AccentHex,
                m.User.StatusText,
                m.User.Presence,
                m.Role,
                m.User.IsBot))
            .ToListAsync(ct);

        return Ok(members);
    }

    [HttpPatch("{serverId:guid}/members/{userId:guid}/role")]
    public async Task<IActionResult> UpdateMemberRole(Guid serverId, Guid userId, [FromBody] UpdateRoleRequest req, CancellationToken ct)
    {
        if (!await rbac.HasRoleAsync(serverId, CurrentUserId, ServerRole.Admin, ct))
            return Forbid();

        var target = await db.ServerMembers.Include(m => m.User)
            .FirstOrDefaultAsync(m => m.ServerId == serverId && m.UserId == userId, ct);
        if (target is null) return NotFound();
        if (target.Role == ServerRole.Owner) return BadRequest(new { error = "Cannot change owner role." });

        var oldRole = target.Role;
        target.Role = req.Role;
        await db.SaveChangesAsync(ct);
        await rbac.LogAuditAsync(serverId, CurrentUserId, CurrentUserName, "RoleUpdated", target.User.Username, $"{oldRole} -> {req.Role}", ct);
        return NoContent();
    }

    [HttpPost("{serverId:guid}/channels")]
    public async Task<ActionResult<ChannelDto>> CreateChannel(Guid serverId, [FromBody] CreateChannelRequest req, CancellationToken ct)
    {
        if (!await rbac.HasRoleAsync(serverId, CurrentUserId, ServerRole.Admin, ct))
            return Forbid();

        var maxOrder = await db.Channels.Where(c => c.ServerId == serverId).MaxAsync(c => (int?)c.SortOrder, ct) ?? 0;
        var channel = new ChannelEntity
        {
            Id = Guid.NewGuid(),
            ServerId = serverId,
            Name = req.Name.Trim(),
            Description = req.Description.Trim(),
            Kind = req.Kind,
            SortOrder = maxOrder + 1
        };
        db.Channels.Add(channel);
        await db.SaveChangesAsync(ct);
        await rbac.LogAuditAsync(serverId, CurrentUserId, CurrentUserName, "ChannelCreated", channel.Name, channel.Kind.ToString(), ct);
        return Ok(channel.ToDto());
    }

    [HttpGet("{serverId:guid}/apps")]
    public async Task<ActionResult<IReadOnlyList<AppIntegrationDto>>> GetApps(Guid serverId, CancellationToken ct)
    {
        if (!await rbac.HasRoleAsync(serverId, CurrentUserId, ServerRole.Member, ct))
            return Forbid();

        var apps = (await db.AppIntegrations
            .AsNoTracking()
            .Where(a => a.ServerId == serverId)
            .OrderBy(a => a.Name)
            .ToListAsync(ct))
            .Select(a => a.ToDto())
            .ToList();
        return Ok(apps);
    }

    [HttpPut("{serverId:guid}/apps/{appKey}")]
    public async Task<ActionResult<AppIntegrationDto>> ToggleApp(Guid serverId, string appKey, [FromBody] ToggleAppRequest req, CancellationToken ct)
    {
        if (!await rbac.HasRoleAsync(serverId, CurrentUserId, ServerRole.Moderator, ct))
            return Forbid();

        var app = await db.AppIntegrations.FirstOrDefaultAsync(a => a.ServerId == serverId && a.Key == appKey, ct);
        if (app is null) return NotFound();

        app.IsEnabled = req.IsEnabled;
        await db.SaveChangesAsync(ct);
        await rbac.LogAuditAsync(serverId, CurrentUserId, CurrentUserName, "AppToggled", app.Name, $"Enabled={req.IsEnabled}", ct);
        await hubContext.Clients.Group(LumivoxHub.ServerGroup(serverId)).SendAsync("AppIntegrationUpdated", app.ToDto(), ct);
        return Ok(app.ToDto());
    }

    [HttpGet("{serverId:guid}/events")]
    public async Task<ActionResult<IReadOnlyList<EventItemDto>>> GetEvents(Guid serverId, CancellationToken ct)
    {
        if (!await rbac.HasRoleAsync(serverId, CurrentUserId, ServerRole.Member, ct))
            return Forbid();

        var uid = CurrentUserId;
        var events = await db.EventItems
            .AsNoTracking()
            .Include(ev => ev.Interests)
            .Where(ev => ev.ServerId == serverId)
            .OrderBy(ev => ev.StartsAt)
            .ToListAsync(ct);

        return Ok(events.Select(ev => ev.ToDto(uid)).ToList());
    }

    [HttpPost("{serverId:guid}/events")]
    public async Task<ActionResult<EventItemDto>> CreateEvent(Guid serverId, [FromBody] CreateEventRequest req, CancellationToken ct)
    {
        if (!await rbac.HasRoleAsync(serverId, CurrentUserId, ServerRole.Moderator, ct))
            return Forbid();

        var ev = new EventItemEntity
        {
            Id = Guid.NewGuid(),
            ServerId = serverId,
            Title = req.Title.Trim(),
            Description = req.Description.Trim(),
            StartsAt = req.StartsAt.ToUniversalTime()
        };
        db.EventItems.Add(ev);
        await db.SaveChangesAsync(ct);
        return Ok(ev.ToDto(CurrentUserId));
    }

    [HttpPost("{serverId:guid}/events/{eventId:guid}/interest")]
    public async Task<ActionResult<EventItemDto>> ToggleEventInterest(Guid serverId, Guid eventId, CancellationToken ct)
    {
        if (!await rbac.HasRoleAsync(serverId, CurrentUserId, ServerRole.Member, ct))
            return Forbid();

        var ev = await db.EventItems.Include(e => e.Interests)
            .FirstOrDefaultAsync(e => e.Id == eventId && e.ServerId == serverId, ct);
        if (ev is null) return NotFound();

        var uid = CurrentUserId;
        var existing = ev.Interests.FirstOrDefault(i => i.UserId == uid);
        if (existing is not null)
            db.EventInterests.Remove(existing);
        else
            db.EventInterests.Add(new EventInterestEntity { Id = Guid.NewGuid(), EventItemId = ev.Id, UserId = uid });

        await db.SaveChangesAsync(ct);
        await db.Entry(ev).Collection(e => e.Interests).LoadAsync(ct);
        return Ok(ev.ToDto(uid));
    }

    [HttpPost("{serverId:guid}/invites")]
    public async Task<ActionResult<InviteDto>> CreateInvite(Guid serverId, [FromBody] CreateInviteRequest req, CancellationToken ct)
    {
        if (!await rbac.HasRoleAsync(serverId, CurrentUserId, ServerRole.Member, ct))
            return Forbid();

        var server = await db.Servers.FindAsync([serverId], ct);
        if (server is null) return NotFound();

        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
        var invite = new InviteEntity
        {
            Id = Guid.NewGuid(),
            ServerId = serverId,
            Code = code,
            CreatedById = CurrentUserId,
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(Math.Clamp(req.ExpiryHours, 1, 720)),
            Uses = 0
        };
        db.Invites.Add(invite);
        await db.SaveChangesAsync(ct);

        return Ok(new InviteDto(invite.Id, serverId, server.Name, invite.Code, invite.ExpiresAt, invite.Uses));
    }

    [HttpPost("invites/{code}/accept")]
    public async Task<ActionResult<ServerDto>> AcceptInvite(string code, CancellationToken ct)
    {
        var invite = await db.Invites.FirstOrDefaultAsync(i => i.Code == code && i.ExpiresAt > DateTimeOffset.UtcNow, ct);
        if (invite is null) return NotFound(new { error = "Invite invalid or expired." });

        invite.Uses++;
        await db.SaveChangesAsync(ct);
        return await JoinServer(invite.ServerId, ct);
    }

    [HttpGet("{serverId:guid}/audit-logs")]
    public async Task<ActionResult<IReadOnlyList<AuditLogDto>>> GetAuditLogs(Guid serverId, CancellationToken ct)
    {
        if (!await rbac.HasRoleAsync(serverId, CurrentUserId, ServerRole.Moderator, ct))
            return Forbid();

        var logs = await db.AuditLogs
            .AsNoTracking()
            .Where(l => l.ServerId == serverId)
            .OrderByDescending(l => l.CreatedAt)
            .Take(100)
            .Select(l => new AuditLogDto(l.Id, l.ServerId, l.ActorName, l.Action, l.Target, l.Details, l.CreatedAt))
            .ToListAsync(ct);

        return Ok(logs);
    }

    [HttpPatch("{serverId:guid}/ai")]
    public async Task<IActionResult> SetServerAiEnabled(Guid serverId, [FromBody] ToggleAppRequest req, CancellationToken ct)
    {
        if (!await rbac.HasRoleAsync(serverId, CurrentUserId, ServerRole.Admin, ct))
            return Forbid();

        var server = await db.Servers.FindAsync([serverId], ct);
        if (server is null) return NotFound();

        server.AiEnabled = req.IsEnabled;
        await db.SaveChangesAsync(ct);
        await rbac.LogAuditAsync(serverId, CurrentUserId, CurrentUserName, "ServerAiToggled", server.Name, $"AiEnabled={req.IsEnabled}", ct);
        return NoContent();
    }
}
