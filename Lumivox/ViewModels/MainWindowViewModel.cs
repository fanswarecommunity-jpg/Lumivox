using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lumivox.Helpers;
using Lumivox.Services;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Enums;
using Lumivox.Shared.Models;
using Microsoft.AspNetCore.SignalR.Client;

namespace Lumivox.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly LumivoxApiClient _api;
    private readonly RealtimeService _realtime;
    private readonly INavigationService _nav;
    private readonly IToastService _toast;
    private readonly ISessionStore _sessionStore;

    public ChatViewModel ChatVm { get; }
    public CircleViewModel CircleVm { get; }
    public KnocksViewModel KnocksVm { get; }
    public VoiceViewModel VoiceVm { get; }
    public PlugboardViewModel PlugboardVm { get; }
    public HappeningsViewModel HappeningsVm { get; }
    public ExploreViewModel ExploreVm { get; }
    public SettingsViewModel SettingsVm { get; }
    public CreateServerViewModel CreateServerVm { get; }

    [ObservableProperty] private ObservableObject? _currentViewModel;
    [ObservableProperty] private string _workspaceTitle = "Starlit Collective";
    [ObservableProperty] private string _headerIcon = "#";
    [ObservableProperty] private string _headerTitle = "plaza";
    [ObservableProperty] private string _headerDescription = "The Collective's living room — drop in, say hi.";
    [ObservableProperty] private bool _isChatView = true;

    [ObservableProperty] private UserDto? _currentUser;
    [ObservableProperty] private ServerDto? _activeServer;
    [ObservableProperty] private ChannelDto? _activeChannel;

    [ObservableProperty] private string _activeNavKey = "plaza";
    [ObservableProperty] private bool _isHomeSelected;
    [ObservableProperty] private bool _isExploreSelected;
    [ObservableProperty] private bool _isSettingsSelected;

    [ObservableProperty] private bool _isMembersOpen = true;
    [ObservableProperty] private bool _isMicMuted;
    [ObservableProperty] private bool _isOfflineBannerVisible;
    [ObservableProperty] private string _offlineBannerText = "Offline — reconnecting to Lumivox Server…";

    [ObservableProperty] private bool _isCompactDensity;

    public ObservableCollection<ServerDto> Servers { get; } = [];
    public ObservableCollection<ChannelDto> TextChannels { get; } = [];
    public ObservableCollection<ChannelDto> VoiceChannels { get; } = [];
    public ObservableCollection<MemberDto> OnlineMembers { get; } = [];
    public ObservableCollection<MemberDto> OfflineMembers { get; } = [];
    public int TotalMemberCount => OnlineMembers.Count + OfflineMembers.Count;

    public event Action? RequestAuthDialog;

    public MainWindowViewModel(
        LumivoxApiClient api,
        RealtimeService realtime,
        INavigationService nav,
        IToastService toast,
        ISessionStore sessionStore,
        ChatViewModel chatVm,
        CircleViewModel circleVm,
        KnocksViewModel knocksVm,
        VoiceViewModel voiceVm,
        PlugboardViewModel plugboardVm,
        HappeningsViewModel happeningsVm,
        ExploreViewModel exploreVm,
        SettingsViewModel settingsVm,
        CreateServerViewModel createServerVm)
    {
        _api = api;
        _realtime = realtime;
        _nav = nav;
        _toast = toast;
        _sessionStore = sessionStore;

        ChatVm = chatVm;
        CircleVm = circleVm;
        KnocksVm = knocksVm;
        VoiceVm = voiceVm;
        PlugboardVm = plugboardVm;
        HappeningsVm = happeningsVm;
        ExploreVm = exploreVm;
        SettingsVm = settingsVm;
        CreateServerVm = createServerVm;

        _nav.Navigated += () =>
        {
            CurrentViewModel = _nav.CurrentViewModel;
            HeaderIcon = _nav.CurrentHeader.Icon;
            HeaderTitle = _nav.CurrentHeader.Title;
            HeaderDescription = _nav.CurrentHeader.Description;
            IsChatView = _nav.CurrentHeader.IsChat;
        };

        _realtime.ConnectionStateChanged += state =>
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                IsOfflineBannerVisible = state != HubConnectionState.Connected;
                OfflineBannerText = state == HubConnectionState.Reconnecting
                    ? "Reconnecting to Lumivox Server…"
                    : "Disconnected from Lumivox Server. Click Retry to reconnect.";
            });
        };

        _realtime.MessageCreated += OnRealtimeMessageForUnread;
        _realtime.PresenceChanged += OnRealtimePresenceChanged;

        CreateServerVm.ServerCreated += async s =>
        {
            Servers.Add(s);
            await SelectServerAsync(s);
        };

        ExploreVm.ServerJoined += async s =>
        {
            if (Servers.All(x => x.Id != s.Id))
                Servers.Add(s);
            await SelectServerAsync(s);
        };

        VoiceVm.LeaveRequested += async () =>
        {
            var firstText = TextChannels.FirstOrDefault();
            if (firstText is not null)
                await OpenTextChannelAsync(firstText);
        };

        SettingsVm.SignedOutRequested += async () =>
        {
            await _realtime.DisconnectAsync();
            RequestAuthDialog?.Invoke();
        };

        SettingsVm.SettingsSaved += ApplySettings;
    }

    public async Task InitializeAfterAuthAsync(CancellationToken ct = default)
    {
        CurrentUser = _api.CurrentUser;
        ApplySettings(_sessionStore.LoadLocalSettings());

        try
        {
            await _realtime.ConnectAsync(_api.BaseUrl, () => _api.AccessToken, ct);
        }
        catch
        {
            IsOfflineBannerVisible = true;
        }

        try
        {
            var servers = await _api.GetMyServersAsync(ct);
            Servers.Clear();
            foreach (var s in servers) Servers.Add(s);

            if (Servers.Count > 0)
                await SelectServerAsync(Servers[0], ct);
            else
                await OpenCircleAsync(ct);
        }
        catch (Exception ex)
        {
            _toast.Show($"Could not load servers: {ex.Message}");
        }
    }

    private void ApplySettings(UserSettingsDto settings)
    {
        MotionSettings.ReduceMotion = settings.ReduceMotion;
        IsCompactDensity = settings.Density == ThemeDensity.Compact;
        if (!string.IsNullOrWhiteSpace(settings.ThemeAccentHex) && Application.Current is not null)
        {
            Application.Current.Resources["AccentBrush"] = new System.Windows.Media.SolidColorBrush(AnimationHelper.C(settings.ThemeAccentHex));
        }
    }

    [RelayCommand]
    private async Task RetryConnectionAsync(CancellationToken ct)
    {
        try
        {
            await _realtime.ConnectAsync(_api.BaseUrl, () => _api.AccessToken, ct);
            await InitializeAfterAuthAsync(ct);
            _toast.Show("✓ Reconnected to Lumivox Server");
        }
        catch (Exception ex)
        {
            _toast.Show($"Still offline: {ex.Message}");
        }
    }

    [RelayCommand]
    public async Task SelectHomeAsync(CancellationToken ct)
    {
        IsHomeSelected = true;
        IsExploreSelected = false;
        IsSettingsSelected = false;
        ActiveServer = null;
        WorkspaceTitle = "Direct messages";
        await OpenCircleAsync(ct);
    }

    [RelayCommand]
    public async Task SelectServerAsync(ServerDto server, CancellationToken ct = default)
    {
        IsHomeSelected = false;
        IsExploreSelected = false;
        IsSettingsSelected = false;
        ActiveServer = server;
        WorkspaceTitle = server.Name;

        // Reset unread count on server selection
        var idx = Servers.IndexOf(server);
        if (idx >= 0 && server.UnreadCount > 0)
        {
            server = server with { UnreadCount = 0 };
            Servers[idx] = server;
            ActiveServer = server;
        }

        TextChannels.Clear();
        VoiceChannels.Clear();
        foreach (var ch in server.Channels.OrderBy(c => c.SortOrder))
        {
            if (ch.Kind == ChannelKind.Text) TextChannels.Add(ch);
            else VoiceChannels.Add(ch);
        }

        await RefreshMembersAsync(server.Id, ct);

        var firstText = TextChannels.FirstOrDefault();
        if (firstText is not null)
            await OpenTextChannelAsync(firstText, ct);
    }

    private async Task RefreshMembersAsync(Guid serverId, CancellationToken ct)
    {
        try
        {
            var members = await _api.GetMembersAsync(serverId, ct);
            OnlineMembers.Clear();
            OfflineMembers.Clear();
            foreach (var m in members)
            {
                if (m.Presence != PresenceStatus.Offline) OnlineMembers.Add(m);
                else OfflineMembers.Add(m);
            }
            OnPropertyChanged(nameof(TotalMemberCount));
        }
        catch
        {
            // ignore
        }
    }

    [RelayCommand]
    public async Task OpenTextChannelAsync(ChannelDto channel, CancellationToken ct = default)
    {
        ActiveChannel = channel;
        ActiveNavKey = $"ch:{channel.Id}";

        var tIdx = TextChannels.IndexOf(channel);
        if (tIdx >= 0 && channel.UnreadCount > 0)
        {
            channel = channel with { UnreadCount = 0 };
            TextChannels[tIdx] = channel;
            ActiveChannel = channel;
        }

        _nav.NavigateTo(ChatVm, new HeaderInfo("#", channel.Name, channel.Description, true));
        var allMembers = OnlineMembers.Concat(OfflineMembers).ToList();
        await ChatVm.LoadChannelAsync(channel, allMembers, TextChannels.ToList(), ct);
    }

    [RelayCommand]
    public async Task OpenVoiceChannelAsync(ChannelDto channel, CancellationToken ct = default)
    {
        ActiveChannel = channel;
        ActiveNavKey = $"vc:{channel.Id}";
        _nav.NavigateTo(VoiceVm, new HeaderInfo("◖", channel.Name, "Voice lounge", false));
        await VoiceVm.JoinRoomAsync(channel, ct);
    }

    [RelayCommand]
    public async Task OpenCircleAsync(CancellationToken ct = default)
    {
        ActiveNavKey = "circle";
        _nav.NavigateTo(CircleVm, new HeaderInfo("◉", "Circle", "Everyone you hang out with.", false));
        await CircleVm.LoadAsync(ct);
    }

    [RelayCommand]
    public async Task OpenKnocksAsync(CancellationToken ct = default)
    {
        ActiveNavKey = "knocks";
        _nav.NavigateTo(KnocksVm, new HeaderInfo("✉", "Knocks", "People who want to say hi.", false));
        await KnocksVm.LoadAsync(ct);
    }

    [RelayCommand]
    public async Task OpenExploreAsync(CancellationToken ct = default)
    {
        IsHomeSelected = false;
        IsExploreSelected = true;
        IsSettingsSelected = false;
        ActiveNavKey = "explore";
        _nav.NavigateTo(ExploreVm, new HeaderInfo("⌕", "Explore", "Find new communities.", false));
        await ExploreVm.LoadAsync(ct);
    }

    [RelayCommand]
    public async Task OpenPlugboardAsync(CancellationToken ct = default)
    {
        if (ActiveServer is null) return;
        ActiveNavKey = "plugboard";
        _nav.NavigateTo(PlugboardVm, new HeaderInfo("▦", "Plugboard", "Bots, commands and integrations.", false));
        await PlugboardVm.LoadAsync(ActiveServer.Id, ct);
    }

    [RelayCommand]
    public async Task OpenHappeningsAsync(CancellationToken ct = default)
    {
        if (ActiveServer is null) return;
        ActiveNavKey = "happenings";
        _nav.NavigateTo(HappeningsVm, new HeaderInfo("◈", "Happenings", "Events across the Collective.", false));
        await HappeningsVm.LoadAsync(ActiveServer.Id, ct);
    }

    [RelayCommand]
    public async Task OpenSettingsAsync(CancellationToken ct = default)
    {
        IsHomeSelected = false;
        IsExploreSelected = false;
        IsSettingsSelected = true;
        ActiveNavKey = "settings";
        _nav.NavigateTo(SettingsVm, new HeaderInfo("⚙", "Settings", "Make Lumivox feel like yours.", false));
        await SettingsVm.LoadAsync(ct);
    }

    [RelayCommand]
    public void OpenCreateServer()
    {
        IsHomeSelected = false;
        IsExploreSelected = false;
        IsSettingsSelected = false;
        ActiveNavKey = "create";
        _nav.NavigateTo(CreateServerVm, new HeaderInfo("＋", "New server", "Start something new.", false));
    }

    [RelayCommand]
    private async Task StartHeaderCallAsync(CancellationToken ct)
    {
        var firstVoice = VoiceChannels.FirstOrDefault();
        if (firstVoice is not null)
            await OpenVoiceChannelAsync(firstVoice, ct);
        else
            _toast.Show("No voice channels in this space.");
    }

    [RelayCommand]
    private void ToggleMembers() => IsMembersOpen = !IsMembersOpen;

    [RelayCommand]
    private void ToggleMic()
    {
        IsMicMuted = !IsMicMuted;
        _toast.Show(IsMicMuted ? "🔇 Microphone muted" : "🎙 Microphone on");
    }

    [RelayCommand]
    private void ShowNotifications() => _toast.Show("🔔 You're all caught up.");

    [RelayCommand]
    private async Task OpenPinsAsync(CancellationToken ct)
    {
        if (IsChatView)
            await ChatVm.OpenPinnedMessagesAsync(ct);
        else
            _toast.Show("📌 Open a text channel to view pinned messages.");
    }

    [RelayCommand]
    private async Task SummarizeChannelAsync(CancellationToken ct)
    {
        if (IsChatView)
            await ChatVm.SummarizeChannelAsync(ct);
    }

    [RelayCommand]
    private void MemberClicked(MemberDto member)
        => _toast.Show($"{member.DisplayName} ({member.Role}) — {(string.IsNullOrEmpty(member.StatusText) ? member.Presence.ToString() : member.StatusText)}");

    private void OnRealtimeMessageForUnread(MessageDto msg)
    {
        if (msg.AuthorId == CurrentUser?.Id) return;
        Application.Current?.Dispatcher.Invoke(() =>
        {
            if (IsChatView && ActiveChannel?.Id == msg.ChannelId) return;

            for (int i = 0; i < TextChannels.Count; i++)
            {
                if (TextChannels[i].Id == msg.ChannelId)
                {
                    TextChannels[i] = TextChannels[i] with { UnreadCount = TextChannels[i].UnreadCount + 1 };
                    break;
                }
            }

            for (int i = 0; i < Servers.Count; i++)
            {
                if (Servers[i].Channels.Any(c => c.Id == msg.ChannelId) && ActiveServer?.Id != Servers[i].Id)
                {
                    Servers[i] = Servers[i] with { UnreadCount = Servers[i].UnreadCount + 1 };
                    break;
                }
            }
        });
    }

    private void OnRealtimePresenceChanged(Guid userId, PresenceStatus presence, string statusText)
    {
        if (ActiveServer is null) return;
        Application.Current?.Dispatcher.Invoke(() => { _ = RefreshMembersAsync(ActiveServer.Id, CancellationToken.None); });
    }
}
