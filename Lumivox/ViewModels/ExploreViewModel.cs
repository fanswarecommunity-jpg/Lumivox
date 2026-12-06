using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lumivox.Services;
using Lumivox.Shared.Models;

namespace Lumivox.ViewModels;

public sealed partial class ExploreViewModel : ObservableObject
{
    private readonly LumivoxApiClient _api;
    private readonly IToastService _toast;

    public event Action<ServerDto>? ServerJoined;

    public ObservableCollection<ServerDto> Communities { get; } = [];

    public ExploreViewModel(LumivoxApiClient api, IToastService toast)
    {
        _api = api;
        _toast = toast;
    }

    public async Task LoadAsync(CancellationToken ct = default)
    {
        try
        {
            var list = await _api.ExploreServersAsync(ct);
            Communities.Clear();
            foreach (var s in list) Communities.Add(s);
        }
        catch (Exception ex)
        {
            _toast.Show($"Failed to load Explore: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task JoinServerAsync(ServerDto server, CancellationToken ct)
    {
        if (server.IsJoined)
        {
            ServerJoined?.Invoke(server);
            return;
        }

        try
        {
            var joined = await _api.JoinServerAsync(server.Id, ct);
            var idx = Communities.IndexOf(server);
            if (idx >= 0) Communities[idx] = joined;
            _toast.Show($"Welcome to {joined.Name}!");
            ServerJoined?.Invoke(joined);
        }
        catch (Exception ex)
        {
            _toast.Show($"Could not join {server.Name}: {ex.Message}");
        }
    }
}
