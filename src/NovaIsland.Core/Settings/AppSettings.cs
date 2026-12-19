using System.Text.Json;
using System.Text.Json.Serialization;
using NovaIsland.Core.Mvvm;
using NovaIsland.Core.Theming;

namespace NovaIsland.Core.Settings;

public enum IslandPosition
{
    /// <summary>Top centre, attached to the top edge like part of the bezel.</summary>
    Integrated,

    /// <summary>Top centre, floating a little below the edge.</summary>
    Center,

    Left,

    Right,

    /// <summary>Top centre moved sideways by <see cref="AppSettings.HorizontalOffset"/>.</summary>
    Custom,
}

/// <summary>Where lyrics appear while a song plays.</summary>
public enum LyricsPlacement
{
    /// <summary>In the closed pill, in place of the title.</summary>
    Inside,

    /// <summary>Growing out of the pill downwards.</summary>
    Below,

    /// <summary>Only on the expanded music page and Home; the closed pill stays as it is.</summary>
    Panel,
}

/// <summary>What the idle pill (nothing playing) shows.</summary>
public enum IdleStyle
{
    /// <summary>Only the small mark, blending into the top edge.</summary>
    Minimal,

    /// <summary>The mark and the time.</summary>
    Clock,
}

/// <summary>Where the line sits inside the minimal pill.</summary>
public enum MinimalAlign
{
    Center,
    Left,
    Right,
}

/// <summary>What the minimal lyrics pill shows when a song has no lyrics.</summary>
public enum LyricsNotFound
{
    /// <summary>A short, muted status.</summary>
    Status,

    /// <summary>Title and artist.</summary>
    Title,

    /// <summary>Only the small mark, as when idle.</summary>
    Idle,
}

/// <summary>Ready-made glass materials. Picking one sets the glass sliders; they can be adjusted afterwards.</summary>
public enum GlassProfile
{
    /// <summary>Very transparent, hardly tinted, minimal edge and glow.</summary>
    Subtle,

    /// <summary>Visible but natural glass with soft highlights.</summary>
    Balanced,

    /// <summary>More blur, highlight and depth; still restrained.</summary>
    Premium,
}

/// <summary>How many lines the automatic lyrics under the pill show.</summary>
public enum LyricsLines
{
    /// <summary>Only the line being sung.</summary>
    Current,

    /// <summary>The line being sung and the next one.</summary>
    CurrentAndNext,
}

public sealed class AppSettings : ObservableObject
{
    private BackgroundSource _source = BackgroundSource.Wallpaper;
    private string _preset = "Aurora";
    private string? _imagePath;
    private string _backgroundColor = "#4A5A8C";
    private string _accentColor = "auto";
    private double _transparency = 0.6;
    private double _blur = 0.6;
    private double _overlay = 0.2;
    private double _border = 0.3;
    private double _highlight = 0.4;
    private double _shadow = 0.45;
    private GlassProfile _glassProfile = GlassProfile.Balanced;
    private bool _minimalLyricsIdle = true;
    private double _lyricsTransition = 0.25;
    private LyricsNotFound _lyricsNotFound = LyricsNotFound.Status;
    private MinimalAlign _minimalAlign = MinimalAlign.Center;
    private double _performanceInterval = 2;
    private bool _showDiskNetwork = true;
    private bool _autoHide;
    private double _autoHideTimeout = 8;
    private double _autoHideSettingsTimeout = 60;
    private bool _hotZone = true;
    private double _animationSpeed = 1;
    private double _motion = 0.5;
    private bool _reducedMotion;
    private double _compactScale = 1;
    private double _expandedWidth = 620;
    private IslandPosition _position = IslandPosition.Integrated;
    private double _verticalOffset;
    private double _horizontalOffset;
    private string? _monitor;
    private bool _hideInFullScreen = true;
    private bool _notifications = true;
    private bool _showLyrics = true;
    private LyricsPlacement _lyricsPlacement = LyricsPlacement.Below;
    private double _closedWidth = 200;
    private double _closedHeight = 34;
    private double _expandedHeight = 252;
    private double _cornerCurve = 1;
    private double _glassIntensity = 1;
    private bool _showVisualizer = true;
    private bool _showArtwork = true;
    private bool _showTitle = true;
    private IdleStyle _idleStyle = IdleStyle.Minimal;
    private bool _hoverExpand = true;
    private bool _autoCollapse = true;
    private double _autoCollapseDelay = 1.2;
    private bool _onlineLyrics = true;
    private bool _showArtist = true;
    private bool _showClock = true;
    private LyricsLines _lyricsLines = LyricsLines.CurrentAndNext;
    private double _lyricsFontSize = 14;
    private double _lyricsOpacity = 0.55;
    private string? _lyricsFolder;
    private Dictionary<string, string> _lrcFiles = [];

    public BackgroundSource Source { get => _source; set => Set(ref _source, Known(value)); }

    public string Preset { get => _preset; set => Set(ref _preset, ThemeBuilder.Find(value).Name); }

    /// <summary>Full path of the user's picture, used when <see cref="Source"/> is Image.</summary>
    public string? ImagePath { get => _imagePath; set => Set(ref _imagePath, value); }

    public string BackgroundColor { get => _backgroundColor; set => Set(ref _backgroundColor, value ?? "#4A5A8C"); }

    /// <summary>"auto" follows the background; otherwise a "#RRGGBB" colour.</summary>
    public string AccentColor { get => _accentColor; set => Set(ref _accentColor, value ?? "auto"); }

    public double Transparency
    {
        get => _transparency;
        set
        {
            if (Set(ref _transparency, Unit(value)))
            {
                Raise(nameof(GlassOpacity));
            }
        }
    }

    /// <summary>How solid the glass body is, 0 (clear) to 1 (dense). The inverse view of <see cref="Transparency"/>.</summary>
    [JsonIgnore]
    public double GlassOpacity { get => 1 - _transparency; set => Transparency = 1 - Unit(value); }

    /// <summary>The material last picked. It is a label only; the sliders hold the real values.</summary>
    public GlassProfile GlassProfile { get => _glassProfile; set => Set(ref _glassProfile, Known(value)); }

    /// <summary>Sets every glass slider to the chosen material.</summary>
    public void ApplyGlassProfile(GlassProfile profile)
    {
        var (transparency, overlay, border, highlight, shadow, blur, intensity) = profile switch
        {
            GlassProfile.Subtle => (0.78, 0.08, 0.18, 0.25, 0.28, 0.4, 0.85),
            GlassProfile.Premium => (0.52, 0.22, 0.42, 0.6, 0.6, 0.85, 1.15),
            _ => (0.6, 0.2, 0.3, 0.4, 0.45, 0.6, 1.0),
        };
        Transparency = transparency;
        Overlay = overlay;
        Border = border;
        Highlight = highlight;
        Shadow = shadow;
        Blur = blur;
        GlassIntensity = intensity;
        GlassProfile = Known(profile);
    }

    /// <summary>Compact pill while music plays: only the line being sung (no artwork, title or controls).</summary>
    public bool MinimalLyricsIdle { get => _minimalLyricsIdle; set => Set(ref _minimalLyricsIdle, value); }

    /// <summary>Seconds a lyric line takes to fade in, 0.1-0.6.</summary>
    public double LyricsTransition { get => _lyricsTransition; set => Set(ref _lyricsTransition, Clamp(value, 0.1, 0.6, 0.25)); }

    public MinimalAlign MinimalAlign { get => _minimalAlign; set => Set(ref _minimalAlign, Known(value)); }

    public LyricsNotFound LyricsNotFound { get => _lyricsNotFound; set => Set(ref _lyricsNotFound, Known(value)); }

    /// <summary>Seconds between Performance samples while the page is open, 1-5.</summary>
    public double PerformanceInterval { get => _performanceInterval; set => Set(ref _performanceInterval, Clamp(value, 1, 5, 2)); }

    /// <summary>Show the disk and network section of the Performance page.</summary>
    public bool ShowDiskNetwork { get => _showDiskNetwork; set => Set(ref _showDiskNetwork, value); }

    /// <summary>Hide the island upward when nothing relevant is happening. Off by default until validated on a device.</summary>
    public bool AutoHide { get => _autoHide; set => Set(ref _autoHide, value); }

    /// <summary>Seconds without relevant activity before the island hides, 3-30.</summary>
    public double AutoHideTimeout { get => _autoHideTimeout; set => Set(ref _autoHideTimeout, Clamp(value, 3, 30, 8)); }

    /// <summary>Seconds without input before an open Settings page stops keeping the island visible, 10-300.</summary>
    public double AutoHideSettingsTimeout { get => _autoHideSettingsTimeout; set => Set(ref _autoHideSettingsTimeout, Clamp(value, 10, 300, 60)); }

    /// <summary>Allow the narrow top-edge hot zone to reveal a hidden island (used from Stage 2B).</summary>
    public bool HotZone { get => _hotZone; set => Set(ref _hotZone, value); }

    public double Blur { get => _blur; set => Set(ref _blur, Unit(value)); }

    /// <summary>Extra darkening over the picture; the readable minimum is always kept.</summary>
    public double Overlay { get => _overlay; set => Set(ref _overlay, Unit(value)); }

    public double Border { get => _border; set => Set(ref _border, Unit(value)); }

    public double Highlight { get => _highlight; set => Set(ref _highlight, Unit(value)); }

    public double Shadow { get => _shadow; set => Set(ref _shadow, Unit(value)); }

    public double AnimationSpeed { get => _animationSpeed; set => Set(ref _animationSpeed, Math.Clamp(value, 0.5, 2)); }

    public double Motion { get => _motion; set => Set(ref _motion, Unit(value)); }

    public bool ReducedMotion { get => _reducedMotion; set => Set(ref _reducedMotion, value); }

    public double CompactScale { get => _compactScale; set => Set(ref _compactScale, Math.Clamp(value, 0.85, 1.3)); }

    public double ExpandedWidth { get => _expandedWidth; set => Set(ref _expandedWidth, Math.Clamp(value, 580, 700)); }

    public IslandPosition Position { get => _position; set => Set(ref _position, Known(value)); }

    /// <summary>Distance from the top edge, in device-independent pixels (0-48).</summary>
    public double VerticalOffset { get => _verticalOffset; set => Set(ref _verticalOffset, Math.Clamp(double.IsNaN(value) ? 0 : value, 0, 48)); }

    /// <summary>Sideways shift from the centre for the Custom position (-400 to 400).</summary>
    public double HorizontalOffset { get => _horizontalOffset; set => Set(ref _horizontalOffset, Math.Clamp(double.IsNaN(value) ? 0 : value, -400, 400)); }

    public string? Monitor { get => _monitor; set => Set(ref _monitor, value); }

    public bool HideInFullScreen { get => _hideInFullScreen; set => Set(ref _hideInFullScreen, value); }

    public bool Notifications { get => _notifications; set => Set(ref _notifications, value); }

    /// <summary>Lyrics appear under the pill by themselves while a song with synchronised lyrics plays.</summary>
    public bool ShowLyrics { get => _showLyrics; set => Set(ref _showLyrics, value); }

    public LyricsPlacement LyricsPlacement { get => _lyricsPlacement; set => Set(ref _lyricsPlacement, Known(value)); }

    /// <summary>Width of the idle pill, 140-320 (Poni's closed pill is 200).</summary>
    public double ClosedWidth { get => _closedWidth; set => Set(ref _closedWidth, Clamp(value, 140, 320, 200)); }

    /// <summary>Height of the idle pill, 26-44 (Poni's closed pill is 32).</summary>
    public double ClosedHeight { get => _closedHeight; set => Set(ref _closedHeight, Clamp(value, 26, 44, 34)); }

    /// <summary>Height of Home; the music page is 36 taller, 220-300.</summary>
    public double ExpandedHeight { get => _expandedHeight; set => Set(ref _expandedHeight, Clamp(value, 220, 300, 252)); }

    /// <summary>How round the corners are, 0.4 (squarer) to 1 (fully round).</summary>
    public double CornerCurve { get => _cornerCurve; set => Set(ref _cornerCurve, Clamp(value, 0.4, 1, 1)); }

    /// <summary>Master strength of the highlights, edges and shadow of the glass, 0.5-1.5.</summary>
    public double GlassIntensity { get => _glassIntensity; set => Set(ref _glassIntensity, Clamp(value, 0.5, 1.5, 1)); }

    /// <summary>Bars driven by the real level of the audio output, in the closed pill.</summary>
    public bool ShowVisualizer { get => _showVisualizer; set => Set(ref _showVisualizer, value); }

    public bool ShowArtwork { get => _showArtwork; set => Set(ref _showArtwork, value); }

    /// <summary>Idle pill content: just the mark (default) or the mark and the time.</summary>
    public IdleStyle IdleStyle { get => _idleStyle; set => Set(ref _idleStyle, Known(value)); }

    /// <summary>The pointer entering the pill opens the panel by itself.</summary>
    public bool HoverExpand { get => _hoverExpand; set => Set(ref _hoverExpand, value); }

    /// <summary>The panel folds back into the pill after the pointer has left it.</summary>
    public bool AutoCollapse { get => _autoCollapse; set => Set(ref _autoCollapse, value); }

    /// <summary>Seconds the pointer may be away before the panel folds, 0.4-3.</summary>
    public double AutoCollapseDelay { get => _autoCollapseDelay; set => Set(ref _autoCollapseDelay, Clamp(value, 0.4, 3, 1.2)); }

    /// <summary>Look the song up on LRCLIB when a song starts. Sends title, artist, album and length to lrclib.net.</summary>
    public bool OnlineLyrics { get => _onlineLyrics; set => Set(ref _onlineLyrics, value); }

    public bool ShowTitle { get => _showTitle; set => Set(ref _showTitle, value); }

    public bool ShowArtist { get => _showArtist; set => Set(ref _showArtist, value); }

    public bool ShowClock { get => _showClock; set => Set(ref _showClock, value); }

    public LyricsLines LyricsLines { get => _lyricsLines; set => Set(ref _lyricsLines, Known(value)); }

    /// <summary>Size of the active line in the pill, 12 to 20.</summary>
    public double LyricsFontSize
    {
        get => _lyricsFontSize;
        set
        {
            if (Set(ref _lyricsFontSize, Math.Clamp(double.IsNaN(value) ? 14 : value, 12, 20)))
            {
                Raise(nameof(LyricsFontSizeNext));
            }
        }
    }

    /// <summary>Size of the upcoming line, a little smaller than the active one.</summary>
    [JsonIgnore]
    public double LyricsFontSizeNext => Math.Round(_lyricsFontSize * 0.86, 1);

    /// <summary>Strength of the lines that are not active, 0.3 to 0.9.</summary>
    public double LyricsOpacity { get => _lyricsOpacity; set => Set(ref _lyricsOpacity, Math.Clamp(double.IsNaN(value) ? 0.55 : value, 0.3, 0.9)); }

    /// <summary>Folder searched for "Artist - Title.lrc"; chosen by the user.</summary>
    public string? LyricsFolder { get => _lyricsFolder; set => Set(ref _lyricsFolder, value); }

    /// <summary>The .lrc file the user picked for a song, by song key (artist|title).</summary>
    public Dictionary<string, string> LrcFiles { get => _lrcFiles; set => Set(ref _lrcFiles, value ?? []); }

    /// <summary>The material for the chosen source. <paramref name="backdrop"/> describes the picture behind it.</summary>
    public Theme ResolveTheme(BackdropInfo backdrop)
    {
        var preset = ThemeBuilder.Find(Preset);
        var (accent, tint) = Source switch
        {
            BackgroundSource.Preset => (preset.Accent, preset.Tint),
            BackgroundSource.Color => ThemeBuilder.FromSource(Rgb.Parse(BackgroundColor, preset.Tint)),
            _ when backdrop.Dominant is { } colour => ThemeBuilder.FromSource(colour),
            _ => (preset.Accent, preset.Tint),
        };
        if (!AccentColor.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            accent = Rgb.Parse(AccentColor, accent);
        }

        var luminance = Source == BackgroundSource.Color
            ? Rgb.Parse(BackgroundColor, preset.Tint).Luminance
            : backdrop.Luminance;
        var gain = GlassIntensity;
        return ThemeBuilder.Build(accent, tint, Transparency, Overlay, luminance,
            Math.Clamp(Border * gain, 0, 1), Math.Clamp(Highlight * gain, 0, 1), Math.Clamp(Shadow * gain, 0, 1));
    }

    /// <summary>Restores every setting; each change is announced like a user edit.</summary>
    public void Reset()
    {
        var defaults = new AppSettings();
        foreach (var property in typeof(AppSettings).GetProperties().Where(p => p.CanWrite))
        {
            // Lyrics files the user chose are data they entered by hand, not appearance; keep them.
            if (property.Name is nameof(LrcFiles) or nameof(LyricsFolder))
            {
                continue;
            }

            property.SetValue(this, property.GetValue(defaults));
        }
    }

    private static double Clamp(double value, double min, double max, double fallback) =>
        Math.Clamp(double.IsNaN(value) ? fallback : value, min, max);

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
