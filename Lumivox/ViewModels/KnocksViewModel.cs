using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using Lumivox.Services;
using Lumivox.Shared.Models;

namespace Lumivox.ViewModels;

public sealed partial class KnocksViewModel : ObservableObject
{
    private readonly LumivoxApiClient _api;
    private readonly RealtimeService _realtime;
    private readonly IToastService _toast;

    [ObservableProperty] private bool _isEmpty;

    public ObservableCollection<FriendRequestDto> Requests { get; } = [];

    public KnocksViewModel(LumivoxApiClient api, RealtimeService realtime, IToastService toast)
    {
        _api = api;
        _realtime = realtime;
        _toast = toast;
        _realtime.KnockReceived += dto => Application.Current?.Dispatcher.Invoke(() =>
        {
            if (Requests.All(r => r.Id != dto.Id))
            {
                Requests.Insert(0, dto);
                IsEmpty = false;
            }
        });
    }

    public async Task LoadAsync(CancellationToken ct = default)
    {
        try
        {
            var items = await _api.GetKnocksAsync(ct);
            Requests.Clear();
            foreach (var r in items) Requests.Add(r);
            IsEmpty = Requests.Count == 0;
        }
        catch (Exception ex)
        {
            _toast.Show($"Failed to load Knocks: {ex.Message}");
        }
    }

    public async Task AcceptAsync(FriendRequestDto req, CancellationToken ct = default)
    {
        await _api.AcceptKnockAsync(req.Id, ct);
        Requests.Remove(req);
        IsEmpty = Requests.Count == 0;
        _toast.Show($"✓ {req.FromUsername} added to your Circle");
    }

    public async Task IgnoreAsync(FriendRequestDto req, CancellationToken ct = default)
    {
        await _api.IgnoreKnockAsync(req.Id, ct);
        Requests.Remove(req);
        IsEmpty = Requests.Count == 0;
        _toast.Show($"{req.FromUsername}'s knock was ignored");
    }
}
