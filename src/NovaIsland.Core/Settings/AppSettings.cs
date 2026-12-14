using System.Text.Json;
using NovaIsland.Core.Mvvm;

namespace NovaIsland.Core.Settings;

public sealed class AppSettings : ObservableObject
{
    private bool _liveBlur = true;
    private bool _animations = true;
    private bool _hideInFullScreen = true;
    private bool _notifications = true;

    public bool LiveBlur
    {
        get => _liveBlur;
        set => Set(ref _liveBlur, value);
    }

    public bool Animations
    {
        get => _animations;
        set => Set(ref _animations, value);
    }

    public bool HideInFullScreen
    {
        get => _hideInFullScreen;
        set => Set(ref _hideInFullScreen, value);
    }

    public bool Notifications
    {
        get => _notifications;
        set => Set(ref _notifications, value);
    }
}

/// <summary>Settings as a small JSON file. A missing or damaged file gives the defaults.</summary>
public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public AppSettings Load()
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options) ?? new()
                : new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    /// <returns>False when the file could not be written.</returns>
    public bool Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, Options));
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
