using System.Text.Json;
using System.Text.Json.Serialization;
using NovaIsland.Core.Mvvm;
using NovaIsland.Core.Theming;

namespace NovaIsland.Core.Settings;

public enum BackdropMode
{
    /// <summary>Blurred wallpaper behind the glass. Nothing on screen is read.</summary>
    Wallpaper,

    /// <summary>Blurred copy of the windows behind. The island is left out of screen captures.</summary>
    Live,

    None,
}

public enum IslandPosition
{
    Left,
    Center,
    Right,
}

public sealed class AppSettings : ObservableObject
{
    private ThemeMode _themeMode = ThemeMode.Adaptive;
    private string _preset = "Midnight";
    private string _accentColor = "#5CA8FF";
    private string _tintColor = "#121E46";
    private double _transparency = 0.5;
    private double _blur = 0.6;
    private double _border = 0.5;
    private double _highlight = 0.55;
    private double _shadow = 0.5;
    private BackdropMode _backdrop = BackdropMode.Wallpaper;
    private double _animationSpeed = 1;
    private double _motion = 0.5;
    private bool _reducedMotion;
    private double _compactScale = 1;
    private double _expandedWidth = 600;
    private IslandPosition _position = IslandPosition.Center;
    private string? _monitor;
    private bool _hideInFullScreen = true;
    private bool _notifications = true;

    public ThemeMode ThemeMode { get => _themeMode; set => Set(ref _themeMode, Known(value)); }

    public string Preset { get => _preset; set => Set(ref _preset, value ?? "Midnight"); }

    public string AccentColor { get => _accentColor; set => Set(ref _accentColor, value ?? "#5CA8FF"); }

    public string TintColor { get => _tintColor; set => Set(ref _tintColor, value ?? "#121E46"); }

    public double Transparency { get => _transparency; set => Set(ref _transparency, Unit(value)); }

    public double Blur { get => _blur; set => Set(ref _blur, Unit(value)); }

    public double Border { get => _border; set => Set(ref _border, Unit(value)); }

    public double Highlight { get => _highlight; set => Set(ref _highlight, Unit(value)); }

    public double Shadow { get => _shadow; set => Set(ref _shadow, Unit(value)); }

    public BackdropMode Backdrop { get => _backdrop; set => Set(ref _backdrop, Known(value)); }

    public double AnimationSpeed { get => _animationSpeed; set => Set(ref _animationSpeed, Math.Clamp(value, 0.5, 2)); }

    public double Motion { get => _motion; set => Set(ref _motion, Unit(value)); }

    public bool ReducedMotion { get => _reducedMotion; set => Set(ref _reducedMotion, value); }

    public double CompactScale { get => _compactScale; set => Set(ref _compactScale, Math.Clamp(value, 0.85, 1.3)); }

    public double ExpandedWidth { get => _expandedWidth; set => Set(ref _expandedWidth, Math.Clamp(value, 560, 680)); }

    public IslandPosition Position { get => _position; set => Set(ref _position, Known(value)); }

    public string? Monitor { get => _monitor; set => Set(ref _monitor, value); }

    public bool HideInFullScreen { get => _hideInFullScreen; set => Set(ref _hideInFullScreen, value); }

    public bool Notifications { get => _notifications; set => Set(ref _notifications, value); }

    /// <summary>The raw accent and tint for the chosen mode. The wallpaper colour is used only when adaptive.</summary>
    public Theme ResolveTheme(Rgb? wallpaper)
    {
        var preset = ThemeBuilder.Find(Preset);
        var fallback = ThemeBuilder.Presets[0];
        var (accent, tint) = ThemeMode switch
        {
            ThemeMode.Manual => (Rgb.Parse(AccentColor, fallback.Accent), Rgb.Parse(TintColor, fallback.Tint)),
            ThemeMode.Adaptive when wallpaper is { } source => ThemeBuilder.FromSource(source),
            ThemeMode.Adaptive => (fallback.Accent, fallback.Tint),
            _ => (preset.Accent, preset.Tint),
        };
        return ThemeBuilder.Build(accent, tint, Transparency, Border, Highlight, Shadow);
    }

    /// <summary>Restores every setting; each change is announced like a user edit.</summary>
    public void Reset()
    {
        var defaults = new AppSettings();
        foreach (var property in typeof(AppSettings).GetProperties().Where(p => p.CanWrite))
        {
            property.SetValue(this, property.GetValue(defaults));
        }
    }

    private static double Unit(double value) => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);

    private static T Known<T>(T value) where T : struct, Enum => Enum.IsDefined(value) ? value : default;
}

/// <summary>Settings as a small JSON file. A missing or damaged file gives the defaults.</summary>
public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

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
