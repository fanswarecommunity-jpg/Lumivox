using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Lumivox.Server.Data;

public sealed class LumivoxDbContext(DbContextOptions<LumivoxDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<RefreshTokenEntity> RefreshTokens => Set<RefreshTokenEntity>();
    public DbSet<ServerEntity> Servers => Set<ServerEntity>();
    public DbSet<ServerMemberEntity> ServerMembers => Set<ServerMemberEntity>();
    public DbSet<ChannelEntity> Channels => Set<ChannelEntity>();
    public DbSet<MessageEntity> Messages => Set<MessageEntity>();
    public DbSet<MessageReactionEntity> MessageReactions => Set<MessageReactionEntity>();
    public DbSet<AttachmentEntity> Attachments => Set<AttachmentEntity>();
    public DbSet<FriendshipEntity> Friendships => Set<FriendshipEntity>();
    public DbSet<FriendRequestEntity> FriendRequests => Set<FriendRequestEntity>();
    public DbSet<AppIntegrationEntity> AppIntegrations => Set<AppIntegrationEntity>();
    public DbSet<EventItemEntity> EventItems => Set<EventItemEntity>();
    public DbSet<EventInterestEntity> EventInterests => Set<EventInterestEntity>();
    public DbSet<InviteEntity> Invites => Set<InviteEntity>();
    public DbSet<AuditLogEntity> AuditLogs => Set<AuditLogEntity>();
    public DbSet<UserSettingsEntity> UserSettings => Set<UserSettingsEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(e =>
        {
            e.HasKey(u => u.Id);
            e.HasIndex(u => u.Username).IsUnique();
            e.HasIndex(u => u.Email).IsUnique();
            e.HasOne(u => u.Settings)
                .WithOne(s => s.User)
                .HasForeignKey<UserSettingsEntity>(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserSettingsEntity>(e =>
        {
            e.HasKey(s => s.UserId);
        });

        modelBuilder.Entity<RefreshTokenEntity>(e =>
        {
            e.HasKey(r => r.Id);
            e.HasIndex(r => r.TokenHash).IsUnique();
            e.HasOne(r => r.User)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ServerMemberEntity>(e =>
        {
            e.HasKey(m => m.Id);
            e.HasIndex(m => new { m.ServerId, m.UserId }).IsUnique();
            e.HasOne(m => m.Server)
                .WithMany(s => s.Members)
                .HasForeignKey(m => m.ServerId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.User)
                .WithMany(u => u.Memberships)
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ChannelEntity>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasOne(c => c.Server)
                .WithMany(s => s.Channels)
                .HasForeignKey(c => c.ServerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MessageEntity>(e =>
        {
            e.HasKey(m => m.Id);
            e.HasIndex(m => new { m.ChannelId, m.CreatedAt });
            e.HasOne(m => m.Channel)
                .WithMany(c => c.Messages)
                .HasForeignKey(m => m.ChannelId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.Author)
                .WithMany()
                .HasForeignKey(m => m.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MessageReactionEntity>(e =>
        {
            e.HasKey(r => r.Id);
            e.HasIndex(r => new { r.MessageId, r.UserId, r.Emoji }).IsUnique();
            e.HasOne(r => r.Message)
                .WithMany(m => m.Reactions)
                .HasForeignKey(r => r.MessageId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AttachmentEntity>(e =>
        {
            e.HasKey(a => a.Id);
            e.HasOne(a => a.Message)
                .WithMany(m => m.Attachments)
                .HasForeignKey(a => a.MessageId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<FriendshipEntity>(e =>
        {
            e.HasKey(f => f.Id);
            e.HasIndex(f => new { f.UserAId, f.UserBId }).IsUnique();
            e.HasOne(f => f.UserA)
                .WithMany()
                .HasForeignKey(f => f.UserAId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(f => f.UserB)
                .WithMany()
                .HasForeignKey(f => f.UserBId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FriendRequestEntity>(e =>
        {
            e.HasKey(fr => fr.Id);
            e.HasOne(fr => fr.FromUser)
                .WithMany()
                .HasForeignKey(fr => fr.FromUserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(fr => fr.ToUser)
                .WithMany()
                .HasForeignKey(fr => fr.ToUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AppIntegrationEntity>(e =>
        {
            e.HasKey(a => a.Id);
            e.HasIndex(a => new { a.ServerId, a.Key }).IsUnique();
            e.HasOne(a => a.Server)
                .WithMany(s => s.Apps)
                .HasForeignKey(a => a.ServerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EventItemEntity>(e =>
        {
            e.HasKey(ev => ev.Id);
            e.HasOne(ev => ev.Server)
                .WithMany(s => s.Events)
                .HasForeignKey(ev => ev.ServerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EventInterestEntity>(e =>
        {
            e.HasKey(ei => ei.Id);
            e.HasIndex(ei => new { ei.EventItemId, ei.UserId }).IsUnique();
            e.HasOne(ei => ei.EventItem)
                .WithMany(ev => ev.Interests)
                .HasForeignKey(ei => ei.EventItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InviteEntity>(e =>
        {
            e.HasKey(i => i.Id);
            e.HasIndex(i => i.Code).IsUnique();
            e.HasOne(i => i.Server)
                .WithMany(s => s.Invites)
                .HasForeignKey(i => i.ServerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLogEntity>(e =>
        {
            e.HasKey(l => l.Id);
            e.HasOne(l => l.Server)
                .WithMany(s => s.AuditLogs)
                .HasForeignKey(l => l.ServerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        if (Database.IsSqlite())
        {
            var dtoConverter = new ValueConverter<DateTimeOffset, string>(
                v => v.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                v => DateTimeOffset.Parse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));

            var nullableDtoConverter = new ValueConverter<DateTimeOffset?, string?>(
                v => v.HasValue ? v.Value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) : null,
                v => string.IsNullOrEmpty(v) ? null : DateTimeOffset.Parse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.ClrType.GetProperties())
                {
                    if (property.PropertyType == typeof(DateTimeOffset))
                    {
                        modelBuilder.Entity(entityType.Name)
                            .Property(property.Name)
                            .HasConversion(dtoConverter);
                    }
                    else if (property.PropertyType == typeof(DateTimeOffset?))
                    {
                        modelBuilder.Entity(entityType.Name)
                            .Property(property.Name)
                            .HasConversion(nullableDtoConverter);
                    }
                }
            }
        }
        else if (Database.IsNpgsql())
        {
            var utcConverter = new ValueConverter<DateTimeOffset, DateTimeOffset>(
                v => v.ToUniversalTime(),
                v => v);

            var nullableUtcConverter = new ValueConverter<DateTimeOffset?, DateTimeOffset?>(
                v => v.HasValue ? v.Value.ToUniversalTime() : null,
                v => v);

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.ClrType.GetProperties())
                {
                    if (property.PropertyType == typeof(DateTimeOffset))
                    {
                        modelBuilder.Entity(entityType.Name)
                            .Property(property.Name)
                            .HasConversion(utcConverter);
                    }
                    else if (property.PropertyType == typeof(DateTimeOffset?))
                    {
                        modelBuilder.Entity(entityType.Name)
                            .Property(property.Name)
                            .HasConversion(nullableUtcConverter);
                    }
                }
            }
        }
    }
}
