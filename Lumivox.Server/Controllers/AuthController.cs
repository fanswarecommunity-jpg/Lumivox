using System.Security.Claims;
using Lumivox.Server.Data;
using Lumivox.Server.Services;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Lumivox.Server.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    LumivoxDbContext db,
    IJwtTokenService jwtService,
    IOptions<JwtOptions> jwtOptions) : ControllerBase
{
    private readonly JwtOptions _jwtOptions = jwtOptions.Value;

    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest req, CancellationToken ct)
    {
        var username = req.Username.Trim();
        var email = req.Email.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || req.Password.Length < 6)
            return BadRequest(new { error = "Valid username, email, and password (min 6 chars) are required." });

        if (await db.Users.AnyAsync(u => u.Username == username || u.Email == email, ct))
            return Conflict(new { error = "Username or email is already taken." });

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Username = username,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
            DisplayName = username,
            AccentHex = string.IsNullOrWhiteSpace(req.AccentHex) ? "#8B5CFF" : req.AccentHex,
            Presence = PresenceStatus.Online,
            AiOptIn = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.Users.Add(user);
        db.UserSettings.Add(new UserSettingsEntity
        {
            UserId = user.Id,
            ThemeAccentHex = user.AccentHex
        });

        // Auto-join Starlit Collective so new users see a lively workspace immediately
        if (await db.Servers.AnyAsync(s => s.Id == SeedData.StarlitServerId, ct))
        {
            db.ServerMembers.Add(new ServerMemberEntity
            {
                Id = Guid.NewGuid(),
                ServerId = SeedData.StarlitServerId,
                UserId = user.Id,
                Role = ServerRole.Member,
                JoinedAt = DateTimeOffset.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
        return Ok(await IssueTokensAsync(user, ct));
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest req, CancellationToken ct)
    {
        var identifier = req.UsernameOrEmail.Trim();
        var lower = identifier.ToLowerInvariant();

        var user = await db.Users.FirstOrDefaultAsync(
            u => u.Username == identifier || u.Email == lower, ct);

        if (user is null || user.IsBot || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            return Unauthorized(new { error = "Invalid credentials." });

        user.Presence = PresenceStatus.Online;
        await db.SaveChangesAsync(ct);

        return Ok(await IssueTokensAsync(user, ct));
    }

    [HttpPost("refresh")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Refresh([FromBody] RefreshTokenRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.RefreshToken))
            return Unauthorized(new { error = "Missing refresh token." });

        var hash = jwtService.HashToken(req.RefreshToken);
        var existing = await db.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.TokenHash == hash, ct);

        if (existing is null || existing.RevokedAt is not null || existing.ExpiresAt <= DateTimeOffset.UtcNow)
            return Unauthorized(new { error = "Refresh token expired or revoked." });

        existing.RevokedAt = DateTimeOffset.UtcNow;
        var response = await IssueTokensAsync(existing.User, ct);
        return Ok(response);
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest? req, CancellationToken ct)
    {
        if (req is not null && !string.IsNullOrWhiteSpace(req.RefreshToken))
        {
            var hash = jwtService.HashToken(req.RefreshToken);
            var existing = await db.RefreshTokens.FirstOrDefaultAsync(r => r.TokenHash == hash, ct);
            if (existing is not null)
                existing.RevokedAt = DateTimeOffset.UtcNow;
        }

        if (Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid))
        {
            var user = await db.Users.FindAsync([uid], ct);
            if (user is not null)
                user.Presence = PresenceStatus.Offline;
        }

        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task<AuthResponse> IssueTokensAsync(AppUser user, CancellationToken ct)
    {
        var (accessToken, expiresAt) = jwtService.CreateAccessToken(user);
        var rawRefresh = jwtService.CreateRefreshToken();
        db.RefreshTokens.Add(new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = jwtService.HashToken(rawRefresh),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(_jwtOptions.RefreshTokenDays),
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return new AuthResponse(accessToken, rawRefresh, expiresAt, user.ToDto());
    }
}
