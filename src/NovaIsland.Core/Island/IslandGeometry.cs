namespace NovaIsland.Core.Island;

public enum IslandState
{
    Compact,
    Home,
    Music,
    Lyrics,
    Prayer,
    System,
    Settings,
    Notification,
}

/// <summary>What the compact pill is currently showing.</summary>
public enum CompactActivity
{
    Idle,
    Music,
    Prayer,

    /// <summary>The music pill with the lyrics strip grown downwards under it.</summary>
    MusicLyrics,
}

public readonly record struct IslandShape(double Width, double Height, double Radius);

public static class IslandGeometry
{
    /// <summary>Fixed size of the transparent host window; it must fit every shape, shadow and overshoot.</summary>
    public const double HostWidth = 760;
    public const double HostHeight = 548;

    /// <summary>Gap between the top of the window and the island.</summary>
    public const double TopMargin = 8;

    public const double DefaultWidth = 620;

    /// <summary>Height of the header (logo, navigation, close) shared by every expanded page.</summary>
    public const double HeaderHeight = 58;

    public static IslandShape For(
        IslandState state,
        CompactActivity activity = CompactActivity.Idle,
        double compactScale = 1,
        double expandedWidth = DefaultWidth,
        double lyricsHeight = 0) => state switch
    {
        IslandState.Compact => Pill(activity, compactScale, lyricsHeight),
        IslandState.Home => new(expandedWidth, 252, 34),
        IslandState.Music => new(expandedWidth, 288, 34),
        IslandState.Lyrics => new(expandedWidth, 288, 34),
        IslandState.Prayer => new(expandedWidth, 262, 34),
        IslandState.System => new(expandedWidth, 252, 34),
        IslandState.Settings => new(expandedWidth, 440, 34),
        IslandState.Notification => new(360, 60, 30),
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    /// <summary>Progress may briefly exceed 1 while a spring overshoots.</summary>
    public static IslandShape Lerp(IslandShape from, IslandShape to, double progress) => new(
        Mix(from.Width, to.Width, progress),
        Mix(from.Height, to.Height, progress),
        Mix(from.Radius, to.Radius, Math.Clamp(progress, 0, 1)));

    private static IslandShape Pill(CompactActivity activity, double scale, double lyricsHeight)
    {
        // The music pill is a small player, so it is taller than the idle one.
        var (width, height) = activity switch
        {
            CompactActivity.Music => (400.0, 56.0),
            CompactActivity.MusicLyrics => (440.0, 56.0 + lyricsHeight),
            CompactActivity.Prayer => (264.0, 40.0),
            _ => (176.0, 40.0),
        };
        var factor = Math.Min(scale, 1.15);
        // A tall pill with lyrics keeps the music pill's corners instead of turning into a capsule.
        var radius = Math.Min(height, 56.0) * factor / 2;
        return new(width * scale, height * factor, radius);
    }

    private static double Mix(double from, double to, double amount) => from + ((to - from) * amount);
}
