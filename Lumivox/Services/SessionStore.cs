using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Enums;
using Lumivox.Shared.Models;

namespace Lumivox.Services;

public sealed record StoredSession(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset ExpiresAt,
    UserDto User,
    string ServerUrl);

public interface ISessionStore
{
    StoredSession? LoadSession();
    void SaveSession(StoredSession session);
    void ClearSession();
    UserSettingsDto LoadLocalSettings();
    void SaveLocalSettings(UserSettingsDto settings);
}

public sealed class SessionStore : ISessionStore
{
    public const string DefaultProductionServerUrl = "https://lumivox-server.onrender.com";

    private readonly string _baseDir;
    private readonly string _sessionPath;
    private readonly string _settingsPath;
    private readonly string _defaultServerUrl;

    public SessionStore(string? customDirectory = null, string? defaultServerUrl = null)
    {
        _baseDir = customDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Lumivox");
        Directory.CreateDirectory(_baseDir);
        _sessionPath = Path.Combine(_baseDir, "session.dat");
        _settingsPath = Path.Combine(_baseDir, "settings.json");
        _defaultServerUrl = string.IsNullOrWhiteSpace(defaultServerUrl)
            ? DefaultProductionServerUrl
            : defaultServerUrl.TrimEnd('/');
    }

    public StoredSession? LoadSession()
    {
        try
        {
            if (!File.Exists(_sessionPath))
                return null;

            var encrypted = File.ReadAllBytes(_sessionPath);
            var raw = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            var json = Encoding.UTF8.GetString(raw);
            return JsonSerializer.Deserialize<StoredSession>(json);
        }
        catch
        {
            return null;
        }
    }

    public void SaveSession(StoredSession session)
    {
        var json = JsonSerializer.Serialize(session);
        var raw = Encoding.UTF8.GetBytes(json);
        var encrypted = ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(_sessionPath, encrypted);
    }

    public void ClearSession()
    {
        if (File.Exists(_sessionPath))
            File.Delete(_sessionPath);
    }

    public UserSettingsDto LoadLocalSettings()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                var parsed = JsonSerializer.Deserialize<UserSettingsDto>(json);
                if (parsed is not null) return parsed;
            }
        }
        catch
        {
            // fall back to defaults
        }

        return new UserSettingsDto(
            "#8B5CFF",
            ThemeDensity.Comfortable,
            true,
            true,
            true,
            true,
            false,
            null,
            null,
            "Ctrl+Shift+M",
            "en-US",
            _defaultServerUrl);
    }

    public void SaveLocalSettings(UserSettingsDto settings)
    {
        var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_settingsPath, json);
    }
}
