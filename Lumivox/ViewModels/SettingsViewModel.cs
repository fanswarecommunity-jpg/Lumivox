using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lumivox.Helpers;
using Lumivox.Services;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Enums;

namespace Lumivox.ViewModels;

public sealed record SettingCategoryItem(string Key, string Glyph, string Name, string Desc);

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly LumivoxApiClient _api;
    private readonly ISessionStore _sessionStore;
    private readonly IVoiceService _voice;
    private readonly IToastService _toast;

    public event Action? SignedOutRequested;
    public event Action<UserSettingsDto>? SettingsSaved;

    [ObservableProperty] private string _activeCategory = "Account";

    // My account
    [ObservableProperty] private string _displayName = string.Empty;
    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private PresenceStatus _presence = PresenceStatus.Online;

    // Appearance
    [ObservableProperty] private string _themeAccentHex = "#8B5CFF";
    [ObservableProperty] private ThemeDensity _density = ThemeDensity.Comfortable;

    // Privacy & safety
    [ObservableProperty] private bool _allowDmsFromServerMembers = true;
    [ObservableProperty] private bool _aiOptIn = true;

    // Voice & video
    [ObservableProperty] private string _selectedInputDevice = "Default Microphone";
    [ObservableProperty] private string _selectedOutputDevice = "Default Speakers";

    // Notifications
    [ObservableProperty] private bool _desktopNotifications = true;
    [ObservableProperty] private bool _soundEffects = true;

    // Keybinds & Language
    [ObservableProperty] private string _pushToTalkKeybind = "Ctrl+Shift+M";
    [ObservableProperty] private string _languageCode = "en-US";

    // Accessibility
    [ObservableProperty] private bool _reduceMotion;

    // Advanced
    [ObservableProperty] private string _serverUrl = SessionStore.DefaultProductionServerUrl;
    [ObservableProperty] private string _logsDirectory = string.Empty;

    public ObservableCollection<string> InputDevices { get; } = [];
    public ObservableCollection<string> OutputDevices { get; } = [];
    public IReadOnlyList<string> AccentChoices { get; } = ["#8B5CFF", "#29D3C5", "#FFB45C", "#FF5C7A", "#3DDC97"];
    public IReadOnlyList<string> LanguageChoices { get; } = ["en-US", "es-ES", "fr-FR", "de-DE", "ja-JP"];

    public IReadOnlyList<SettingCategoryItem> Categories { get; } =
    [
        new("Account",       "👤", "My account",       "Name, email and sign-in"),
        new("Appearance",    "🎨", "Appearance",       "Themes and density"),
        new("Privacy",       "🔒", "Privacy & safety", "Who can reach you"),
        new("Connected",     "🧩", "Connected apps",   "Authorized integrations"),
        new("Voice",         "🎙", "Voice & video",    "Devices and quality"),
        new("Notifications", "🔔", "Notifications",    "Pings and sounds"),
        new("Keybinds",      "⌨", "Keybinds",         "Shortcuts your way"),
        new("Language",      "🌐", "Language",         "Region and time"),
        new("Accessibility", "♿", "Accessibility",    "Motion and contrast"),
        new("Advanced",      "🛠", "Advanced",         "Developer options"),
    ];

    public SettingsViewModel(
        LumivoxApiClient api,
        ISessionStore sessionStore,
        IVoiceService voice,
        IToastService toast)
    {
        _api = api;
        _sessionStore = sessionStore;
        _voice = voice;
        _toast = toast;
        LogsDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Lumivox",
            "logs");
    }

    public async Task LoadAsync(CancellationToken ct = default)
    {
        InputDevices.Clear();
        foreach (var d in _voice.GetInputDevices()) InputDevices.Add(d);
        OutputDevices.Clear();
        foreach (var d in _voice.GetOutputDevices()) OutputDevices.Add(d);

        var user = _api.CurrentUser;
        if (user is not null)
        {
            DisplayName = user.DisplayName;
            StatusText = user.StatusText;
            Presence = user.Presence;
        }

        try
        {
            var s = await _api.GetSettingsAsync(ct);
            ApplyFromDto(s);
        }
        catch
        {
            ApplyFromDto(_sessionStore.LoadLocalSettings());
        }
    }

    private void ApplyFromDto(UserSettingsDto s)
    {
        ThemeAccentHex = s.ThemeAccentHex;
        Density = s.Density;
        AllowDmsFromServerMembers = s.AllowDmsFromServerMembers;
        AiOptIn = s.AiOptIn;
        DesktopNotifications = s.DesktopNotifications;
        SoundEffects = s.SoundEffects;
        ReduceMotion = s.ReduceMotion;
        MotionSettings.ReduceMotion = s.ReduceMotion;
        PushToTalkKeybind = s.PushToTalkKeybind;
        LanguageCode = s.LanguageCode;
        ServerUrl = _api.BaseUrl;
        SelectedInputDevice = s.PreferredInputDevice is not null && InputDevices.Contains(s.PreferredInputDevice)
            ? s.PreferredInputDevice
            : InputDevices.FirstOrDefault() ?? "Default Microphone";
        SelectedOutputDevice = s.PreferredOutputDevice is not null && OutputDevices.Contains(s.PreferredOutputDevice)
            ? s.PreferredOutputDevice
            : OutputDevices.FirstOrDefault() ?? "Default Speakers";
    }

    partial void OnReduceMotionChanged(bool value) => MotionSettings.ReduceMotion = value;

    [RelayCommand]
    private void SelectCategory(string key) => ActiveCategory = key;

    [RelayCommand]
    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(DisplayName))
            {
                await _api.UpdateProfileAsync(
                    new UpdateProfileRequest(DisplayName.Trim(), StatusText.Trim(), Presence, AiOptIn, ThemeAccentHex),
                    ct);
            }

            var dto = new UserSettingsDto(
                ThemeAccentHex,
                Density,
                AllowDmsFromServerMembers,
                AiOptIn,
                DesktopNotifications,
                SoundEffects,
                ReduceMotion,
                SelectedInputDevice,
                SelectedOutputDevice,
                PushToTalkKeybind,
                LanguageCode,
                ServerUrl.Trim());

            _voice.SetDevices(SelectedInputDevice, SelectedOutputDevice);
            _sessionStore.SaveLocalSettings(dto);
            await _api.UpdateSettingsAsync(dto, ct);

            SettingsSaved?.Invoke(dto);
            _toast.Show("✓ Settings saved");
        }
        catch (Exception ex)
        {
            _toast.Show($"Could not save settings: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task SignOutAsync(CancellationToken ct)
    {
        await _api.LogoutAsync(ct);
        SignedOutRequested?.Invoke();
    }
}
