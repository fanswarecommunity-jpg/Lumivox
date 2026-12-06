using System.Security.Claims;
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
[Route("api/users")]
public sealed class UsersController(
    LumivoxDbContext db,
    IHubContext<LumivoxHub> hubContext) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> GetMe(CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == CurrentUserId, ct);
        return user is null ? NotFound() : Ok(user.ToDto());
    }

    [HttpPatch("me")]
    public async Task<ActionResult<UserDto>> UpdateProfile([FromBody] UpdateProfileRequest req, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == CurrentUserId, ct);
        if (user is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(req.DisplayName))
            user.DisplayName = req.DisplayName.Trim();
        if (req.StatusText is not null)
            user.StatusText = req.StatusText.Trim();
        if (req.Presence.HasValue)
            user.Presence = req.Presence.Value;
        if (req.AiOptIn.HasValue)
            user.AiOptIn = req.AiOptIn.Value;
        if (!string.IsNullOrWhiteSpace(req.AccentHex))
            user.AccentHex = req.AccentHex.Trim();

        await db.SaveChangesAsync(ct);
        await hubContext.Clients.All.SendAsync("PresenceChanged", user.Id, user.Presence, user.StatusText, ct);
        return Ok(user.ToDto());
    }

    [HttpGet("me/settings")]
    public async Task<ActionResult<UserSettingsDto>> GetSettings(CancellationToken ct)
    {
        var serverBaseUrl = $"{Request.Scheme}://{Request.Host}";
        var s = await db.UserSettings.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == CurrentUserId, ct);
        if (s is null)
            return Ok(new UserSettingsDto("#8B5CFF", ThemeDensity.Comfortable, true, true, true, true, false, null, null, "Ctrl+Shift+M", "en-US", serverBaseUrl));

        return Ok(new UserSettingsDto(
            s.ThemeAccentHex,
            s.Density,
            s.AllowDmsFromServerMembers,
            s.AiOptIn,
            s.DesktopNotifications,
            s.SoundEffects,
            s.ReduceMotion,
            s.PreferredInputDevice,
            s.PreferredOutputDevice,
            s.PushToTalkKeybind,
            s.LanguageCode,
            serverBaseUrl));
    }

    [HttpPut("me/settings")]
    public async Task<ActionResult<UserSettingsDto>> UpdateSettings([FromBody] UserSettingsDto dto, CancellationToken ct)
    {
        var s = await db.UserSettings.FirstOrDefaultAsync(x => x.UserId == CurrentUserId, ct);
        if (s is null)
        {
            s = new UserSettingsEntity { UserId = CurrentUserId };
            db.UserSettings.Add(s);
        }

        s.ThemeAccentHex = dto.ThemeAccentHex;
        s.Density = dto.Density;
        s.AllowDmsFromServerMembers = dto.AllowDmsFromServerMembers;
        s.AiOptIn = dto.AiOptIn;
        s.DesktopNotifications = dto.DesktopNotifications;
        s.SoundEffects = dto.SoundEffects;
        s.ReduceMotion = dto.ReduceMotion;
        s.PreferredInputDevice = dto.PreferredInputDevice;
        s.PreferredOutputDevice = dto.PreferredOutputDevice;
        s.PushToTalkKeybind = dto.PushToTalkKeybind;
        s.LanguageCode = dto.LanguageCode;

        var user = await db.Users.FindAsync([CurrentUserId], ct);
        if (user is not null)
            user.AiOptIn = dto.AiOptIn;

        await db.SaveChangesAsync(ct);
        return Ok(dto);
    }

    [HttpGet("friends")]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetFriends(CancellationToken ct)
    {
        var uid = CurrentUserId;
        var friendships = await db.Friendships
            .AsNoTracking()
            .Include(f => f.UserA)
            .Include(f => f.UserB)
            .Where(f => f.UserAId == uid || f.UserBId == uid)
            .ToListAsync(ct);

        var friends = friendships
            .Select(f => f.UserAId == uid ? f.UserB.ToDto() : f.UserA.ToDto())
            .OrderByDescending(u => u.Presence != PresenceStatus.Offline)
            .ThenBy(u => u.DisplayName)
            .ToList();

        return Ok(friends);
    }

    [HttpGet("knocks")]
    public async Task<ActionResult<IReadOnlyList<FriendRequestDto>>> GetKnocks(CancellationToken ct)
    {
        var uid = CurrentUserId;
        var requests = await db.FriendRequests
            .AsNoTracking()
            .Include(fr => fr.FromUser)
            .Where(fr => fr.ToUserId == uid && fr.Status == FriendRequestStatus.Pending)
            .OrderByDescending(fr => fr.CreatedAt)
            .Select(fr => new FriendRequestDto(
                fr.Id,
                fr.FromUserId,
                fr.FromUser.DisplayName,
                fr.FromUser.AccentHex,
                fr.Note,
                fr.Status,
                fr.CreatedAt))
            .ToListAsync(ct);

        return Ok(requests);
    }

    [HttpPost("knocks")]
    public async Task<ActionResult<FriendRequestDto>> SendKnock([FromBody] SendFriendRequestDto req, CancellationToken ct)
    {
        var uid = CurrentUserId;
        var target = await db.Users.FirstOrDefaultAsync(u => u.Username == req.TargetUsername.Trim(), ct);
        if (target is null) return NotFound(new { error = "User not found." });
        if (target.Id == uid) return BadRequest(new { error = "Cannot knock yourself." });

        bool alreadyFriends = await db.Friendships.AnyAsync(
            f => (f.UserAId == uid && f.UserBId == target.Id) || (f.UserAId == target.Id && f.UserBId == uid), ct);
        if (alreadyFriends) return Conflict(new { error = "Already in your Circle." });

        var fromUser = await db.Users.FindAsync([uid], ct);
        var entity = new FriendRequestEntity
        {
            Id = Guid.NewGuid(),
            FromUserId = uid,
            ToUserId = target.Id,
            Note = string.IsNullOrWhiteSpace(req.Note) ? "Wants to connect in Circle" : req.Note.Trim(),
            Status = FriendRequestStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.FriendRequests.Add(entity);
        await db.SaveChangesAsync(ct);

        var dto = new FriendRequestDto(
            entity.Id,
            uid,
            fromUser?.DisplayName ?? "User",
            fromUser?.AccentHex ?? "#8B5CFF",
            entity.Note,
            entity.Status,
            entity.CreatedAt);

        await hubContext.Clients.Group(LumivoxHub.UserGroup(target.Id)).SendAsync("KnockReceived", dto, ct);
        return Ok(dto);
    }

    [HttpPost("knocks/{requestId:guid}/accept")]
    public async Task<IActionResult> AcceptKnock(Guid requestId, CancellationToken ct)
    {
        var uid = CurrentUserId;
        var fr = await db.FriendRequests.FirstOrDefaultAsync(x => x.Id == requestId && x.ToUserId == uid, ct);
        if (fr is null) return NotFound();

        fr.Status = FriendRequestStatus.Accepted;
        bool exists = await db.Friendships.AnyAsync(
            f => (f.UserAId == fr.FromUserId && f.UserBId == fr.ToUserId) || (f.UserAId == fr.ToUserId && f.UserBId == fr.FromUserId), ct);

        if (!exists)
        {
            db.Friendships.Add(new FriendshipEntity
            {
                Id = Guid.NewGuid(),
                UserAId = fr.FromUserId,
                UserBId = fr.ToUserId,
                CreatedAt = DateTimeOffset.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
        await hubContext.Clients.Group(LumivoxHub.UserGroup(fr.FromUserId)).SendAsync("FriendRequestAccepted", uid, ct);
        return NoContent();
    }

    [HttpPost("knocks/{requestId:guid}/ignore")]
    public async Task<IActionResult> IgnoreKnock(Guid requestId, CancellationToken ct)
    {
        var uid = CurrentUserId;
        var fr = await db.FriendRequests.FirstOrDefaultAsync(x => x.Id == requestId && x.ToUserId == uid, ct);
        if (fr is null) return NotFound();

        fr.Status = FriendRequestStatus.Ignored;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
