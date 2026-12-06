using CommunityToolkit.Mvvm.ComponentModel;

namespace Lumivox.Services;

public sealed record HeaderInfo(string Icon, string Title, string Description, bool IsChat);

public interface INavigationService
{
    ObservableObject? CurrentViewModel { get; }
    HeaderInfo CurrentHeader { get; }
    event Action? Navigated;
    void NavigateTo(ObservableObject viewModel, HeaderInfo header);
}

public sealed class NavigationService : INavigationService
{
    public ObservableObject? CurrentViewModel { get; private set; }
    public HeaderInfo CurrentHeader { get; private set; } = new("#", "plaza", "The Collective's living room — drop in, say hi.", true);

    public event Action? Navigated;

    public void NavigateTo(ObservableObject viewModel, HeaderInfo header)
    {
        CurrentViewModel = viewModel;
        CurrentHeader = header;
        Navigated?.Invoke();
    }
}
