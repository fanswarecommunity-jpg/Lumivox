using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lumivox.Services;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Models;

namespace Lumivox.ViewModels;

public sealed partial class HappeningsViewModel : ObservableObject
{
    private readonly LumivoxApiClient _api;
    private readonly IToastService _toast;

    private Guid _serverId;

    [ObservableProperty] private string _newTitle = string.Empty;
    [ObservableProperty] private string _newDescription = string.Empty;

    public ObservableCollection<EventItemDto> Events { get; } = [];

    public HappeningsViewModel(LumivoxApiClient api, IToastService toast)
    {
        _api = api;
        _toast = toast;
    }

    public async Task LoadAsync(Guid serverId, CancellationToken ct = default)
    {
        _serverId = serverId;
        try
        {
            var list = await _api.GetEventsAsync(serverId, ct);
            Events.Clear();
            foreach (var ev in list) Events.Add(ev);
        }
        catch (Exception ex)
        {
            _toast.Show($"Failed to load Happenings: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ToggleInterestAsync(EventItemDto ev, CancellationToken ct)
    {
        try
        {
            var updated = await _api.ToggleEventInterestAsync(_serverId, ev.Id, ct);
            var idx = Events.IndexOf(ev);
            if (idx >= 0) Events[idx] = updated;
            _toast.Show(updated.IsInterested ? $"We'll remind you about {updated.Title}" : "Reminder removed");
        }
        catch (Exception ex)
        {
            _toast.Show(ex.Message);
        }
    }
}
