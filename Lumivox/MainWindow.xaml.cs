using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Lumivox.Helpers;
using Lumivox.Services;
using Lumivox.Shared.Models;
using Lumivox.ViewModels;
using Lumivox.Views;

namespace Lumivox;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _vm;
    private readonly LumivoxApiClient _api;
    private readonly ISessionStore _sessionStore;
    private readonly IToastService _toastService;

    private bool _membersOpen = true;
    private int _toastId;

    public MainWindow(
        MainWindowViewModel vm,
        LumivoxApiClient api,
        ISessionStore sessionStore,
        IToastService toastService)
    {
        InitializeComponent();
        _vm = vm;
        _api = api;
        _sessionStore = sessionStore;
        _toastService = toastService;

        DataContext = _vm;
        _toastService.ToastRequested += msg => Dispatcher.Invoke(() => ShowToast(msg));
        _vm.RequestAuthDialog += () => { _ = Dispatcher.InvokeAsync(AuthenticateAndInitAsync); };
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (!MotionSettings.ReduceMotion)
        {
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(380)));
            AnimationHelper.FadeIn(RailBar, 0, -30, 0);
            AnimationHelper.FadeIn(SidePanel, 90, -30, 0);
            AnimationHelper.FadeIn(ContentGrid, 180, 0, 18);
            AnimationHelper.FadeIn(MembersPane, 270, 30, 0);
        }

        await AuthenticateAndInitAsync();
    }

    private async Task AuthenticateAndInitAsync()
    {
        var saved = _sessionStore.LoadSession();
        if (saved is not null)
        {
            _api.RestoreSession(saved);
            try
            {
                await _api.GetMeAsync();
                await _vm.InitializeAfterAuthAsync();
                return;
            }
            catch (System.Net.Http.HttpRequestException ex) when (ex.StatusCode != System.Net.HttpStatusCode.Unauthorized)
            {
                // Server is temporarily unreachable (e.g. cold start or offline); keep session and show reconnect banner
                _toastService.Show("Lumivox server is unreachable right now. Retrying…");
                await _vm.InitializeAfterAuthAsync();
                return;
            }
            catch
            {
                if (await _api.TryRefreshAsync())
                {
                    await _vm.InitializeAfterAuthAsync();
                    return;
                }
            }
        }

        var dlg = new AuthDialog(_api) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            await _vm.InitializeAfterAuthAsync();
        }
        else
        {
            Close();
        }
    }

    private async void ServerRailButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.DataContext is ServerDto server)
            await _vm.SelectServerAsync(server);
    }

    private void ServerRailItem_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el)
            AnimationHelper.FadeIn(el, 0, -16, 0);
    }

    private async void TextChannel_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.DataContext is ChannelDto ch)
            await _vm.OpenTextChannelAsync(ch);
    }

    private async void VoiceChannel_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.DataContext is ChannelDto ch)
            await _vm.OpenVoiceChannelAsync(ch);
    }

    private async void Search_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _vm.IsChatView)
        {
            await _vm.ChatVm.RunSearchAsync(SearchBox.Text.Trim());
        }
    }

    private void ToggleMembers_Click(object sender, RoutedEventArgs e)
    {
        _membersOpen = !_membersOpen;
        _vm.ToggleMembersCommand.Execute(null);
        if (MotionSettings.ReduceMotion)
        {
            MembersPane.Width = _membersOpen ? 260 : 0;
            return;
        }

        MembersPane.BeginAnimation(WidthProperty, new DoubleAnimation(_membersOpen ? 260 : 0, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
        });
    }

    private async void ShowToast(string text)
    {
        var id = ++_toastId;
        ToastText.Text = text;

        if (MotionSettings.ReduceMotion)
        {
            ToastBar.Opacity = 1;
            ToastTx.Y = 0;
        }
        else
        {
            ToastBar.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)));
            ToastTx.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(380))
            {
                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 },
            });
        }

        await Task.Delay(2400);
        if (id != _toastId) return;

        if (MotionSettings.ReduceMotion)
        {
            ToastBar.Opacity = 0;
        }
        else
        {
            ToastBar.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)));
            ToastTx.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(24, TimeSpan.FromMilliseconds(260)));
        }
    }
}
