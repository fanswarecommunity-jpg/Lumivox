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
        PasswordBox.Password = "Lumivox123!";
    }

    private void ToggleMode_Click(object sender, RoutedEventArgs e)
    {
        _isRegister = !_isRegister;
        EmailPanel.Visibility = _isRegister ? Visibility.Visible : Visibility.Collapsed;
        SubmitBtn.Content = _isRegister ? "Create Account  ✦" : "Sign In  ✦";
        ToggleModeBtn.Content = _isRegister ? "Already have an account? Sign In" : "Need an account? Register";
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        SubmitBtn.IsEnabled = false;

        try
        {
            _api.SetBaseUrl(ServerUrlBox.Text.Trim());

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
        catch (Exception ex)
        {
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
        }
        finally
        {
            SubmitBtn.IsEnabled = true;
        }
    }
}
