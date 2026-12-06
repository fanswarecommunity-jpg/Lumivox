using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lumivox.Services;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Models;

namespace Lumivox.ViewModels;

public sealed partial class CreateServerViewModel : ObservableObject
{
    private readonly LumivoxApiClient _api;
    private readonly IToastService _toast;

    public event Action<ServerDto>? ServerCreated;

    [ObservableProperty] private string _serverName = string.Empty;
    [ObservableProperty] private string _description = string.Empty;
    [ObservableProperty] private bool _isBusy;

    public CreateServerViewModel(LumivoxApiClient api, IToastService toast)
    {
        _api = api;
        _toast = toast;
    }

    [RelayCommand]
    private async Task CreateAsync(CancellationToken ct)
    {
        var name = ServerName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            _toast.Show("Pick a name first ✎");
            return;
        }

        IsBusy = true;
        try
        {
            var created = await _api.CreateServerAsync(new CreateServerRequest(name, Description.Trim()), ct);
            ServerName = string.Empty;
            Description = string.Empty;
            _toast.Show($"✦ “{created.Name}” created!");
            ServerCreated?.Invoke(created);
        }
        catch (Exception ex)
        {
            _toast.Show($"Could not create server: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }
}
