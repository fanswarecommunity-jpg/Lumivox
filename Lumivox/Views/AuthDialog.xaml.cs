using System.Net.Http;
using System.Windows;
using Lumivox.Services;
using Lumivox.Shared.Contracts;

namespace Lumivox.Views;

public partial class AuthDialog : Window
{
    private readonly LumivoxApiClient _api;
    private bool _isRegister;

    public AuthDialog(LumivoxApiClient api)
    {
        InitializeComponent();
        _api = api;
        ServerUrlBox.Text = _api.BaseUrl;
    }

    private void ToggleMode_Click(object sender, RoutedEventArgs e)
    {
        _isRegister = !_isRegister;
        EmailPanel.Visibility = _isRegister ? Visibility.Visible : Visibility.Collapsed;
        SubmitBtn.Content = _isRegister ? "Create Account  ✦" : "Sign In  ✦";
        ToggleModeBtn.Content = _isRegister ? "Already have an account? Sign In" : "Need an account? Register";
        ErrorText.Visibility = Visibility.Collapsed;
        StatusText.Visibility = Visibility.Collapsed;
    }

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        StatusText.Text = "Connecting to Lumivox server…";
        StatusText.Visibility = Visibility.Visible;
        SubmitBtn.IsEnabled = false;
        ToggleModeBtn.IsEnabled = false;

        try
        {
            var customUrl = ServerUrlBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(customUrl))
                _api.SetBaseUrl(customUrl);

            if (_isRegister)
            {
                await _api.RegisterAsync(new RegisterRequest(
                    UsernameBox.Text.Trim(),
                    EmailBox.Text.Trim(),
                    PasswordBox.Password));
            }
            else
            {
                await _api.LoginAsync(new LoginRequest(
                    UsernameBox.Text.Trim(),
                    PasswordBox.Password));
            }

            DialogResult = true;
            Close();
        }
        catch (TaskCanceledException)
        {
            ShowFriendlyError("Connection timed out. The server may be waking up or unreachable — please try again in a few seconds.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode is null)
        {
            ShowFriendlyError("Unable to reach the Lumivox server. Please check your internet connection and try again.");
        }
        catch (Exception ex)
        {
            ShowFriendlyError(ex.Message);
        }
        finally
        {
            StatusText.Visibility = Visibility.Collapsed;
            SubmitBtn.IsEnabled = true;
            ToggleModeBtn.IsEnabled = true;
        }
    }

    private void ShowFriendlyError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
