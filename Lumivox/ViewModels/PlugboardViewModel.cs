using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lumivox.Services;
using Lumivox.Shared.Models;

namespace Lumivox.ViewModels;

public sealed partial class PlugboardViewModel : ObservableObject
{
    private readonly LumivoxApiClient _api;
    private readonly RealtimeService _realtime;
    private readonly IToastService _toast;

    private Guid _serverId;

    public ObservableCollection<AppIntegrationDto> Apps { get; } = [];

    public PlugboardViewModel(LumivoxApiClient api, RealtimeService realtime, IToastService toast)
    {
        _api = api;
        _realtime = realtime;
        _toast = toast;

        _realtime.AppIntegrationUpdated += dto =>
        {
            if (dto.ServerId != _serverId) return;
            Application.Current?.Dispatcher.Invoke(() =>
            {
                for (int i = 0; i < Apps.Count; i++)
                {
                    if (Apps[i].Id == dto.Id) { Apps[i] = dto; return; }
                }
            });
        };
    }

    public async Task LoadAsync(Guid serverId, CancellationToken ct = default)
    {
        _serverId = serverId;
        try
        {
            var list = await _api.GetAppsAsync(serverId, ct);
            Apps.Clear();
            foreach (var a in list) Apps.Add(a);
        }
        catch (Exception ex)
        {
            _toast.Show($"Failed to load Plugboard: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ToggleAppAsync(AppIntegrationDto app, CancellationToken ct)
    {
        try
        {
            var updated = await _api.ToggleAppAsync(_serverId, app.Key, !app.IsEnabled, ct);
            var idx = Apps.IndexOf(app);
            if (idx >= 0) Apps[idx] = updated;
            _toast.Show($"{updated.Name} {(updated.IsEnabled ? "enabled" : "disabled")}");
        }
        catch (Exception ex)
        {
            _toast.Show($"Cannot toggle {app.Name}: {ex.Message}");
        }
    }
}
