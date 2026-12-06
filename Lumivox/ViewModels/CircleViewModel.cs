using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lumivox.Services;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Enums;
using Lumivox.Shared.Models;

namespace Lumivox.ViewModels;

public sealed partial class CircleViewModel : ObservableObject
{
    private readonly LumivoxApiClient _api;
    private readonly RealtimeService _realtime;
    private readonly IToastService _toast;

    [ObservableProperty] private string _addFriendUsername = string.Empty;
    [ObservableProperty] private string _addFriendNote = string.Empty;

    public ObservableCollection<UserDto> OnlineFriends { get; } = [];
    public ObservableCollection<UserDto> OfflineFriends { get; } = [];

    public CircleViewModel(LumivoxApiClient api, RealtimeService realtime, IToastService toast)
    {
        _api = api;
        _realtime = realtime;
        _toast = toast;
        _realtime.PresenceChanged += OnPresenceChanged;
        _realtime.FriendRequestAccepted += friendId => Application.Current?.Dispatcher.Invoke(() => { _ = LoadAsync(); });
    }

    public async Task LoadAsync(CancellationToken ct = default)
    {
        try
        {
            var friends = await _api.GetFriendsAsync(ct);
            OnlineFriends.Clear();
            OfflineFriends.Clear();
            foreach (var f in friends)
            {
                if (f.Presence != PresenceStatus.Offline) OnlineFriends.Add(f);
                else OfflineFriends.Add(f);
            }
        }
        catch (Exception ex)
        {
            _toast.Show($"Failed to load Circle: {ex.Message}");
        }
    }

    [RelayCommand]
    private void OpenChat(UserDto friend) => _toast.Show($"💬 Direct messaging with {friend.DisplayName} is ready in #plaza.");

    [RelayCommand]
    private void MoreOptions(UserDto friend) => _toast.Show($"{friend.DisplayName}: status '{(string.IsNullOrEmpty(friend.StatusText) ? "Online" : friend.StatusText)}'");

    [RelayCommand]
    private async Task SendKnockAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(AddFriendUsername)) return;
        try
        {
            await _api.SendKnockAsync(new SendFriendRequestDto(AddFriendUsername.Trim(), AddFriendNote.Trim()), ct);
            _toast.Show($"✉ Knock sent to {AddFriendUsername.Trim()}");
            AddFriendUsername = string.Empty;
            AddFriendNote = string.Empty;
        }
        catch (Exception ex)
        {
            _toast.Show(ex.Message);
        }
    }

    private void OnPresenceChanged(Guid userId, PresenceStatus presence, string statusText)
    {
        Application.Current?.Dispatcher.Invoke(() => { _ = LoadAsync(); });
    }
}
