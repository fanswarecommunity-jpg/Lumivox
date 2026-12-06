using System.Security.Cryptography;
using Lumivox.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Lumivox.Server.Data;

public static class SeedData
{
    public static readonly Guid AlexId   = Guid.Parse("11111111-1111-1111-1111-111111111101");
    public static readonly Guid LyraId   = Guid.Parse("11111111-1111-1111-1111-111111111102");
    public static readonly Guid JunoId   = Guid.Parse("11111111-1111-1111-1111-111111111103");
    public static readonly Guid AxelId   = Guid.Parse("11111111-1111-1111-1111-111111111104");
    public static readonly Guid SageId   = Guid.Parse("11111111-1111-1111-1111-111111111105");
    public static readonly Guid EchoId   = Guid.Parse("11111111-1111-1111-1111-111111111106");
    public static readonly Guid KiroId   = Guid.Parse("11111111-1111-1111-1111-111111111107");
    public static readonly Guid EmberId  = Guid.Parse("11111111-1111-1111-1111-111111111108");
    public static readonly Guid LumiId   = Guid.Parse("11111111-1111-1111-1111-111111111109");

    public static readonly Guid StarlitServerId = Guid.Parse("22222222-2222-2222-2222-222222222201");
    public static readonly Guid ArcadeServerId  = Guid.Parse("22222222-2222-2222-2222-222222222202");

    public static async Task SeedAsync(LumivoxDbContext db, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct))
            return;

        // Seeded community NPCs use a random per-install password so no known/default credentials exist in production.
        string randomSeedSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        string seedHash = BCrypt.Net.BCrypt.HashPassword(randomSeedSecret);
        var now = DateTimeOffset.UtcNow;

        var users = new List<AppUser>
        {
            new() { Id = AlexId, Username = "alex", Email = "alex@lumivox.local", PasswordHash = seedHash, DisplayName = "Alex", AccentHex = "#8B5CFF", StatusText = "Exploring Lumivox", Presence = PresenceStatus.Online, AiOptIn = true },
            new() { Id = LyraId,   Username = "Lyra",   Email = "lyra@lumivox.local",   PasswordHash = seedHash, DisplayName = "Lyra",   AccentHex = "#29D3C5", StatusText = "Mixing a playlist", Presence = PresenceStatus.Online, AiOptIn = true },
            new() { Id = JunoId,   Username = "Juno",   Email = "juno@lumivox.local",   PasswordHash = seedHash, DisplayName = "Juno",   AccentHex = "#FFB45C", StatusText = "Building a new loadout", Presence = PresenceStatus.Online, AiOptIn = true },
            new() { Id = AxelId,   Username = "Axel",   Email = "axel@lumivox.local",   PasswordHash = seedHash, DisplayName = "Axel",   AccentHex = "#B084FF", StatusText = "In Arcade Den", Presence = PresenceStatus.Online, AiOptIn = true },
            new() { Id = SageId,   Username = "Sage",   Email = "sage@lumivox.local",   PasswordHash = seedHash, DisplayName = "Sage",   AccentHex = "#7FA6FF", StatusText = "", Presence = PresenceStatus.Offline, AiOptIn = true },
            new() { Id = EchoId,   Username = "Echo",   Email = "echo@lumivox.local",   PasswordHash = seedHash, DisplayName = "Echo",   AccentHex = "#FF7FB0", StatusText = "", Presence = PresenceStatus.Offline, AiOptIn = true },
            new() { Id = KiroId,   Username = "Kiro",   Email = "kiro@lumivox.local",   PasswordHash = seedHash, DisplayName = "Kiro",   AccentHex = "#6FE0A0", StatusText = "", Presence = PresenceStatus.Offline, AiOptIn = true },
            new() { Id = EmberId,  Username = "Ember",  Email = "ember@lumivox.local",  PasswordHash = seedHash, DisplayName = "Ember",  AccentHex = "#FF8A5C", StatusText = "", Presence = PresenceStatus.Offline, AiOptIn = true },
            new() { Id = LumiId,   Username = "Lumi",   Email = "lumi@lumivox.local",   PasswordHash = seedHash, DisplayName = "Lumi",   AccentHex = "#29D3C5", StatusText = "Gemini Hydrogen Assistant", Presence = PresenceStatus.Online, AiOptIn = true, IsBot = true },
        };

        db.Users.AddRange(users);

        foreach (var u in users)
        {
            db.UserSettings.Add(new UserSettingsEntity
            {
                UserId = u.Id,
                ThemeAccentHex = u.AccentHex,
                Density = ThemeDensity.Comfortable,
                AllowDmsFromServerMembers = true,
                AiOptIn = true,
                DesktopNotifications = true,
                SoundEffects = true,
                ReduceMotion = false,
                PushToTalkKeybind = "Ctrl+Shift+M",
                LanguageCode = "en-US"
            });
        }

        var starlit = new ServerEntity
        {
            Id = StarlitServerId,
            Name = "Starlit Collective",
            ShortGlyph = "S",
            GradientStartHex = "#29D3C5",
            GradientEndHex = "#1B8E9A",
            Description = "The Collective's living room, voice lounges, and creative space.",
            IsDiscoverable = true,
            AiEnabled = true,
            OwnerId = AlexId,
            CreatedAt = now
        };

        var arcade = new ServerEntity
        {
            Id = ArcadeServerId,
            Name = "Arcade Den",
            ShortGlyph = "A",
            GradientStartHex = "#FFB45C",
            GradientEndHex = "#E5654A",
            Description = "Clips, edits, tournaments, and high-score chases.",
            IsDiscoverable = true,
            AiEnabled = true,
            OwnerId = AxelId,
            CreatedAt = now
        };

        var exploreServers = new List<ServerEntity>
        {
            new() { Id = Guid.NewGuid(), Name = "Pixel Orchard",    ShortGlyph = "🍎", GradientStartHex = "#6FE0A0", GradientEndHex = "#2FA56C", Description = "Cozy pixel-art makers • 2.4k online", IsDiscoverable = true, AiEnabled = true, OwnerId = LyraId, CreatedAt = now },
            new() { Id = Guid.NewGuid(), Name = "Night Owls Radio", ShortGlyph = "📻", GradientStartHex = "#8B5CFF", GradientEndHex = "#4F7CFF", Description = "Late-night talk and lo-fi • 1.1k online", IsDiscoverable = true, AiEnabled = true, OwnerId = JunoId, CreatedAt = now },
            new() { Id = Guid.NewGuid(), Name = "Synthwave Café",   ShortGlyph = "🌆", GradientStartHex = "#FF7FB0", GradientEndHex = "#C2375A", Description = "Retro beats and neon vibes • 860 online", IsDiscoverable = true, AiEnabled = true, OwnerId = EchoId, CreatedAt = now },
            new() { Id = Guid.NewGuid(), Name = "Speedrun Harbor",  ShortGlyph = "⚡", GradientStartHex = "#FFB45C", GradientEndHex = "#E5654A", Description = "Routes, splits and world records • 3.2k online", IsDiscoverable = true, AiEnabled = true, OwnerId = KiroId, CreatedAt = now },
            new() { Id = Guid.NewGuid(), Name = "Study Lagoon",     ShortGlyph = "📚", GradientStartHex = "#29D3C5", GradientEndHex = "#1B8E9A", Description = "Focus rooms and quiet company • 5.0k online", IsDiscoverable = true, AiEnabled = true, OwnerId = SageId, CreatedAt = now },
            new() { Id = Guid.NewGuid(), Name = "Retro Relay",      ShortGlyph = "🎮", GradientStartHex = "#B084FF", GradientEndHex = "#6B45D6", Description = "Classic games, modern friends • 970 online", IsDiscoverable = true, AiEnabled = true, OwnerId = EmberId, CreatedAt = now },
        };

        db.Servers.Add(starlit);
        db.Servers.Add(arcade);
        db.Servers.AddRange(exploreServers);

        // Memberships for Starlit Collective & Arcade Den
        var starlitMembers = new (Guid UserId, ServerRole Role)[]
        {
            (AlexId, ServerRole.Owner),
            (LyraId, ServerRole.Admin),
            (JunoId, ServerRole.Moderator),
            (AxelId, ServerRole.Member),
            (SageId, ServerRole.Member),
            (EchoId, ServerRole.Member),
            (KiroId, ServerRole.Member),
            (EmberId, ServerRole.Member),
        };
        foreach (var (uid, role) in starlitMembers)
        {
            db.ServerMembers.Add(new ServerMemberEntity { Id = Guid.NewGuid(), ServerId = StarlitServerId, UserId = uid, Role = role, JoinedAt = now });
            db.ServerMembers.Add(new ServerMemberEntity { Id = Guid.NewGuid(), ServerId = ArcadeServerId, UserId = uid, Role = uid == AxelId ? ServerRole.Owner : (uid == AlexId ? ServerRole.Admin : ServerRole.Member), JoinedAt = now });
        }

        // Seed explore servers with a default channel each
        foreach (var es in exploreServers)
        {
            db.ServerMembers.Add(new ServerMemberEntity { Id = Guid.NewGuid(), ServerId = es.Id, UserId = es.OwnerId, Role = ServerRole.Owner, JoinedAt = now });
            db.Channels.Add(new ChannelEntity { Id = Guid.NewGuid(), ServerId = es.Id, Name = "plaza", Description = $"Welcome to {es.Name}!", Kind = ChannelKind.Text, SortOrder = 0 });
            db.Channels.Add(new ChannelEntity { Id = Guid.NewGuid(), ServerId = es.Id, Name = "Lounge", Description = "Voice lounge", Kind = ChannelKind.Voice, SortOrder = 1 });
        }

        // Channels for Starlit Collective
        var chPlaza = new ChannelEntity { Id = Guid.Parse("33333333-3333-3333-3333-333333333301"), ServerId = StarlitServerId, Name = "plaza", Description = "The Collective's living room — drop in, say hi.", Kind = ChannelKind.Text, SortOrder = 0 };
        var chBeacon = new ChannelEntity { Id = Guid.Parse("33333333-3333-3333-3333-333333333302"), ServerId = StarlitServerId, Name = "beacon", Description = "Official news and updates from the crew.", Kind = ChannelKind.Text, SortOrder = 1 };
        var chClips = new ChannelEntity { Id = Guid.Parse("33333333-3333-3333-3333-333333333303"), ServerId = StarlitServerId, Name = "clip-vault", Description = "Best clips, edits and screenshots.", Kind = ChannelKind.Text, SortOrder = 2 };
        var chStatic = new ChannelEntity { Id = Guid.Parse("33333333-3333-3333-3333-333333333304"), ServerId = StarlitServerId, Name = "static", Description = "Off-topic noise. Anything goes (be kind).", Kind = ChannelKind.Text, SortOrder = 3 };
        var vcStarlit = new ChannelEntity { Id = Guid.Parse("33333333-3333-3333-3333-333333333305"), ServerId = StarlitServerId, Name = "Starlit Lounge", Description = "Voice lounge", Kind = ChannelKind.Voice, SortOrder = 4 };
        var vcArcade = new ChannelEntity { Id = Guid.Parse("33333333-3333-3333-3333-333333333306"), ServerId = StarlitServerId, Name = "Arcade Den", Description = "Voice lounge", Kind = ChannelKind.Voice, SortOrder = 5 };

        // Channels for Arcade Den server
        var chArcadeClips = new ChannelEntity { Id = Guid.Parse("33333333-3333-3333-3333-333333333307"), ServerId = ArcadeServerId, Name = "clip-vault", Description = "Best clips, edits and screenshots.", Kind = ChannelKind.Text, SortOrder = 0 };
        var chArcadeLobby = new ChannelEntity { Id = Guid.Parse("33333333-3333-3333-3333-333333333308"), ServerId = ArcadeServerId, Name = "plaza", Description = "Arcade matchmaking & squad finder.", Kind = ChannelKind.Text, SortOrder = 1 };
        var vcArcadeMain = new ChannelEntity { Id = Guid.Parse("33333333-3333-3333-3333-333333333309"), ServerId = ArcadeServerId, Name = "Arcade Voice", Description = "Voice lounge", Kind = ChannelKind.Voice, SortOrder = 2 };

        db.Channels.AddRange(chPlaza, chBeacon, chClips, chStatic, vcStarlit, vcArcade, chArcadeClips, chArcadeLobby, vcArcadeMain);

        // Messages
        db.Messages.AddRange(
            new MessageEntity { Id = Guid.NewGuid(), ChannelId = chPlaza.Id, AuthorId = LyraId, Content = "Hey everyone, welcome to the Collective! 👋", CreatedAt = now.AddMinutes(-32), IsPinned = true },
            new MessageEntity { Id = Guid.NewGuid(), ChannelId = chPlaza.Id, AuthorId = JunoId, Content = "Anyone up for a round later? I opened a new voice room.", CreatedAt = now.AddMinutes(-24) },
            new MessageEntity { Id = Guid.NewGuid(), ChannelId = chPlaza.Id, AuthorId = AlexId, Content = "Sounds good, I'll be around. 🔥", CreatedAt = now.AddMinutes(-12) },

            new MessageEntity { Id = Guid.NewGuid(), ChannelId = chBeacon.Id, AuthorId = AxelId, Content = "📣 Friday Night Showdown is on! Check Happenings for details.", CreatedAt = now.AddHours(-2) },
            new MessageEntity { Id = Guid.NewGuid(), ChannelId = chBeacon.Id, AuthorId = LyraId, Content = "New roles are live — grab yours in the Plugboard.", CreatedAt = now.AddHours(-1) },

            new MessageEntity { Id = Guid.NewGuid(), ChannelId = chClips.Id, AuthorId = JunoId, Content = "Just dropped my newest edit 🎬 sync is clean this time.", CreatedAt = now.AddHours(-3) },
            new MessageEntity { Id = Guid.NewGuid(), ChannelId = chClips.Id, AuthorId = EmberId, Content = "That transition at 0:07 is insane.", CreatedAt = now.AddHours(-2) },

            new MessageEntity { Id = Guid.NewGuid(), ChannelId = chStatic.Id, AuthorId = EchoId, Content = "Unpopular opinion: pineapple on pizza is elite.", CreatedAt = now.AddHours(-4) },
            new MessageEntity { Id = Guid.NewGuid(), ChannelId = chStatic.Id, AuthorId = AxelId, Content = "Blocked. Reported. Deleted. 😂", CreatedAt = now.AddHours(-3) },

            new MessageEntity { Id = Guid.NewGuid(), ChannelId = chArcadeClips.Id, AuthorId = JunoId, Content = "Welcome to Arcade Den! Drop your fastest clips here.", CreatedAt = now.AddHours(-1) }
        );

        // Friendships (Circle: Lyra, Juno, Axel, Sage)
        db.Friendships.AddRange(
            new FriendshipEntity { Id = Guid.NewGuid(), UserAId = AlexId, UserBId = LyraId, CreatedAt = now },
            new FriendshipEntity { Id = Guid.NewGuid(), UserAId = AlexId, UserBId = JunoId, CreatedAt = now },
            new FriendshipEntity { Id = Guid.NewGuid(), UserAId = AlexId, UserBId = AxelId, CreatedAt = now },
            new FriendshipEntity { Id = Guid.NewGuid(), UserAId = AlexId, UserBId = SageId, CreatedAt = now }
        );

        // Friend Requests (Knocks: Echo, Kiro, Ember)
        db.FriendRequests.AddRange(
            new FriendRequestEntity { Id = Guid.NewGuid(), FromUserId = EchoId, ToUserId = AlexId, Note = "Wants to join your next game night", Status = FriendRequestStatus.Pending, CreatedAt = now.AddMinutes(-40) },
            new FriendRequestEntity { Id = Guid.NewGuid(), FromUserId = KiroId, ToUserId = AlexId, Note = "Saw your clip in clip-vault", Status = FriendRequestStatus.Pending, CreatedAt = now.AddMinutes(-25) },
            new FriendRequestEntity { Id = Guid.NewGuid(), FromUserId = EmberId, ToUserId = AlexId, Note = "Mutual friend: Lyra", Status = FriendRequestStatus.Pending, CreatedAt = now.AddMinutes(-10) }
        );

        // Plugboard Apps
        foreach (var sid in new[] { StarlitServerId, ArcadeServerId })
        {
            db.AppIntegrations.AddRange(
                new AppIntegrationEntity { Id = Guid.NewGuid(), ServerId = sid, Key = "beacon-bot", Name = "Beacon Bot", Description = "Scheduled announcements and reminders.", Glyph = "📣", GradientStartHex = "#8B5CFF", GradientEndHex = "#4F7CFF", IsEnabled = true },
                new AppIntegrationEntity { Id = Guid.NewGuid(), ServerId = sid, Key = "soundwave", Name = "Soundwave", Description = "Queue music inside voice lounges.", Glyph = "🎵", GradientStartHex = "#29D3C5", GradientEndHex = "#1B8E9A", IsEnabled = true },
                new AppIntegrationEntity { Id = Guid.NewGuid(), ServerId = sid, Key = "guardian", Name = "Guardian", Description = "Auto-moderation and spam shield.", Glyph = "🛡", GradientStartHex = "#FF5C7A", GradientEndHex = "#C2375A", IsEnabled = true },
                new AppIntegrationEntity { Id = Guid.NewGuid(), ServerId = sid, Key = "lumi", Name = "Lumi", Description = "Gemini Hydrogen assistant (@Lumi, summaries, translation).", Glyph = "✦", GradientStartHex = "#29D3C5", GradientEndHex = "#8B5CFF", IsEnabled = true },
                new AppIntegrationEntity { Id = Guid.NewGuid(), ServerId = sid, Key = "pixel-poll", Name = "Pixel Poll", Description = "Quick polls and community votes.", Glyph = "📊", GradientStartHex = "#FFB45C", GradientEndHex = "#E5654A", IsEnabled = false },
                new AppIntegrationEntity { Id = Guid.NewGuid(), ServerId = sid, Key = "relay", Name = "Relay", Description = "Webhooks to connect outside services.", Glyph = "🔗", GradientStartHex = "#6FE0A0", GradientEndHex = "#2FA56C", IsEnabled = false }
            );
        }

        // Happenings Events
        db.EventItems.AddRange(
            new EventItemEntity { Id = Guid.NewGuid(), ServerId = StarlitServerId, Title = "Friday Night Showdown", Description = "Bracket-style duels • 8:00 PM • Arcade Den", StartsAt = new DateTimeOffset(2026, 12, 12, 20, 0, 0, TimeSpan.Zero) },
            new EventItemEntity { Id = Guid.NewGuid(), ServerId = StarlitServerId, Title = "Clip Critique Hour", Description = "Bring an edit, get kind feedback • 6:30 PM • clip-vault", StartsAt = new DateTimeOffset(2026, 12, 15, 18, 30, 0, TimeSpan.Zero) },
            new EventItemEntity { Id = Guid.NewGuid(), ServerId = StarlitServerId, Title = "Starlit Listening Party", Description = "Everyone adds one track • 9:00 PM • Starlit Lounge", StartsAt = new DateTimeOffset(2026, 12, 20, 21, 0, 0, TimeSpan.Zero) }
        );

        await db.SaveChangesAsync(ct);
    }
}
