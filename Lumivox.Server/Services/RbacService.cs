using Lumivox.Server.Data;
using Lumivox.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Lumivox.Server.Services;

public interface IRbacService
{
    Task<ServerMemberEntity?> GetMembershipAsync(Guid serverId, Guid userId, CancellationToken ct = default);
    Task<bool> HasRoleAsync(Guid serverId, Guid userId, ServerRole minRole, CancellationToken ct = default);
    Task LogAuditAsync(Guid serverId, Guid actorUserId, string actorName, string action, string target, string details, CancellationToken ct = default);
}

public sealed class RbacService(LumivoxDbContext db) : IRbacService
{
    public Task<ServerMemberEntity?> GetMembershipAsync(Guid serverId, Guid userId, CancellationToken ct = default)
        => db.ServerMembers.FirstOrDefaultAsync(m => m.ServerId == serverId && m.UserId == userId, ct);

    public async Task<bool> HasRoleAsync(Guid serverId, Guid userId, ServerRole minRole, CancellationToken ct = default)
    {
        var member = await GetMembershipAsync(serverId, userId, ct);
        return member is not null && member.Role >= minRole;
    }

    public async Task LogAuditAsync(
        Guid serverId,
        Guid actorUserId,
        string actorName,
        string action,
        string target,
        string details,
        CancellationToken ct = default)
    {
        db.AuditLogs.Add(new AuditLogEntity
        {
            Id = Guid.NewGuid(),
            ServerId = serverId,
            ActorUserId = actorUserId,
            ActorName = actorName,
            Action = action,
            Target = target,
            Details = details,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }
}
