namespace Lumivox.Services;

public interface IToastService
{
    event Action<string>? ToastRequested;
    void Show(string message);
}

public sealed class ToastService : IToastService
{
    public event Action<string>? ToastRequested;

    public void Show(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
            ToastRequested?.Invoke(message);
    }
}
