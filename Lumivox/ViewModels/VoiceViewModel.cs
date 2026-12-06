using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lumivox.Services;
using Lumivox.Shared.Models;

namespace Lumivox.ViewModels;

public sealed partial class VoiceViewModel : ObservableObject
{
    private readonly IVoiceService _voice;
    private readonly LumivoxApiClient _api;
    private readonly RealtimeService _realtime;
    private readonly IToastService _toast;

    public event Action? LeaveRequested;

    [ObservableProperty] private Guid _channelId;
    [ObservableProperty] private string _roomName = "Starlit Lounge";
    [ObservableProperty] private bool _isMuted;
    [ObservableProperty] private bool _isDeafened;
    [ObservableProperty] private string _selectedInputDevice = "Default Microphone";
    [ObservableProperty] private string _selectedOutputDevice = "Default Speakers";

    public ObservableCollection<VoiceParticipantDto> Participants { get; } = [];
    public ObservableCollection<string> InputDevices { get; } = [];
    public ObservableCollection<string> OutputDevices { get; } = [];

    public VoiceViewModel(
        IVoiceService voice,
        LumivoxApiClient api,
        RealtimeService realtime,
        IToastService toast)
    {
        _voice = voice;
        _api = api;
        _realtime = realtime;
        _toast = toast;

        _realtime.VoiceParticipantsUpdated += OnParticipantsUpdated;
        _realtime.VoiceParticipantStateChanged += OnParticipantStateChanged;
    }

    public async Task JoinRoomAsync(ChannelDto channel, CancellationToken ct = default)
    {
        ChannelId = channel.Id;
        RoomName = channel.Name;

        InputDevices.Clear();
        foreach (var d in _voice.GetInputDevices()) InputDevices.Add(d);
        OutputDevices.Clear();
        foreach (var d in _voice.GetOutputDevices()) OutputDevices.Add(d);

        var settings = await _api.GetSettingsAsync(ct);
        SelectedInputDevice = settings.PreferredInputDevice is not null && InputDevices.Contains(settings.PreferredInputDevice)
            ? settings.PreferredInputDevice
            : InputDevices.FirstOrDefault() ?? "Default Microphone";
        SelectedOutputDevice = settings.PreferredOutputDevice is not null && OutputDevices.Contains(settings.PreferredOutputDevice)
            ? settings.PreferredOutputDevice
            : OutputDevices.FirstOrDefault() ?? "Default Speakers";

        _voice.SetDevices(SelectedInputDevice, SelectedOutputDevice);

        var uid = _api.CurrentUser?.Id ?? Guid.Empty;
        await _voice.JoinAsync(channel.Id, uid, ct);
        IsMuted = _voice.IsMuted;
        IsDeafened = _voice.IsDeafened;
    }

    partial void OnSelectedInputDeviceChanged(string value) => _voice.SetDevices(value, SelectedOutputDevice);
    partial void OnSelectedOutputDeviceChanged(string value) => _voice.SetDevices(SelectedInputDevice, value);

    [RelayCommand]
    private async Task ToggleMuteAsync()
    {
        await _voice.SetMutedAsync(!IsMuted);
        IsMuted = _voice.IsMuted;
    }

    [RelayCommand]
    private async Task ToggleDeafenAsync()
    {
        await _voice.SetDeafenedAsync(!IsDeafened);
        IsDeafened = _voice.IsDeafened;
        IsMuted = _voice.IsMuted;
    }

    [RelayCommand]
    private void ShareScreen()
        => _toast.Show("🖥 Screen share is scoped as an optional DXGI/DesktopDuplication phase.");

    [RelayCommand]
    private async Task LeaveAsync()
    {
        await _voice.LeaveAsync();
        Participants.Clear();
        _toast.Show("You left the lounge.");
        LeaveRequested?.Invoke();
    }

    private void OnParticipantsUpdated(Guid channelId, List<VoiceParticipantDto> list)
    {
        if (channelId != ChannelId) return;
        Application.Current?.Dispatcher.Invoke(() =>
        {
            Participants.Clear();
            foreach (var p in list) Participants.Add(p);
        });
    }

    private void OnParticipantStateChanged(VoiceParticipantDto updated)
    {
        if (updated.ChannelId != ChannelId) return;
        Application.Current?.Dispatcher.Invoke(() =>
        {
            for (int i = 0; i < Participants.Count; i++)
            {
                if (Participants[i].UserId == updated.UserId)
                {
                    Participants[i] = updated;
                    return;
                }
            }
            Participants.Add(updated);
        });
    }
}
