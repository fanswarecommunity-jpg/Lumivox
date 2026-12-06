namespace Lumivox.Shared.Enums;

public enum ChannelKind
{
    Text = 0,
    Voice = 1
}

public enum ServerRole
{
    Member = 0,
    Moderator = 1,
    Admin = 2,
    Owner = 3
}

public enum FriendRequestStatus
{
    Pending = 0,
    Accepted = 1,
    Ignored = 2
}

public enum PresenceStatus
{
    Offline = 0,
    Online = 1,
    Idle = 2,
    DoNotDisturb = 3
}

public enum ThemeDensity
{
    Comfortable = 0,
    Compact = 1
}
