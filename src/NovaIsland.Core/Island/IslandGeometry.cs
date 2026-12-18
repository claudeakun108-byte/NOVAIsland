namespace NovaIsland.Core.Island;

public enum IslandState
{
    Compact,
    Home,
    Music,
    Lyrics,
    Prayer,
    System,
    Performance,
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

    /// <summary>Minimal lyrics idle: a slim pill that holds only the line being sung.</summary>
    MusicMinimal,
}

public readonly record struct IslandShape(double Width, double Height, double Radius);

/// <summary>The sizes the user can change. Poni's closed 200×32 and expanded 680×196/268 were the starting references.</summary>
public sealed record IslandMetrics(
    double ClosedWidth = 200,
    double ClosedHeight = 34,
    double ExpandedHeight = 252,
    double CornerCurve = 1)
{
    public static readonly IslandMetrics Default = new();
}

public static class IslandGeometry
{
    /// <summary>Fixed size of the transparent host window; it must fit every shape, shadow and overshoot.</summary>
    public const double HostWidth = 760;
    public const double HostHeight = 600;

    /// <summary>Gap between the top of the window and the island.</summary>
    public const double TopMargin = 8;

    public const double DefaultWidth = 620;

    /// <summary>Height of the Performance dashboard (header included).</summary>
    public const double PerformanceHeight = 448;

    /// <summary>Height of the header (logo, navigation, close) shared by every expanded page.</summary>
    public const double HeaderHeight = 58;

    public static IslandShape For(
        IslandState state,
        CompactActivity activity = CompactActivity.Idle,
        double compactScale = 1,
        double expandedWidth = DefaultWidth,
        double lyricsHeight = 0,
        IslandMetrics? metrics = null) => For(state, activity, compactScale, expandedWidth, lyricsHeight, metrics ?? IslandMetrics.Default, 0);

    private static IslandShape For(
        IslandState state, CompactActivity activity, double compactScale, double expandedWidth,
        double lyricsHeight, IslandMetrics m, int _)
    {
        var curve = Math.Clamp(m.CornerCurve, 0.4, 1);
        var radius = 34 * curve;
        var height = Math.Clamp(m.ExpandedHeight, 220, 300);
        return state switch
        {
            IslandState.Compact => Pill(activity, compactScale, lyricsHeight, m),
            IslandState.Home => new(expandedWidth, height, radius),
            IslandState.Music => new(expandedWidth, height + 36, radius),
            IslandState.Lyrics => new(expandedWidth, height + 36, radius),
            IslandState.Prayer => new(expandedWidth, height + 10, radius),
            IslandState.System => new(expandedWidth, height, radius),
            IslandState.Performance => new(expandedWidth, PerformanceHeight, radius),
            IslandState.Settings => new(expandedWidth, 520, radius),
            IslandState.Notification => new(360, 60, 30),
            _ => throw new ArgumentOutOfRangeException(nameof(state)),
        };
    }

    /// <summary>Progress may briefly exceed 1 while a spring overshoots.</summary>
    public static IslandShape Lerp(IslandShape from, IslandShape to, double progress) => new(
        Mix(from.Width, to.Width, progress),
        Mix(from.Height, to.Height, progress),
        Mix(from.Radius, to.Radius, Math.Clamp(progress, 0, 1)));

    private static IslandShape Pill(CompactActivity activity, double scale, double lyricsHeight, IslandMetrics m)
    {
        var closedWidth = Math.Clamp(m.ClosedWidth, 140, 320);
        var closedHeight = Math.Clamp(m.ClosedHeight, 26, 44);
        var musicHeight = closedHeight + 6;
        var (width, height) = activity switch
        {
            CompactActivity.Music => (ClosedLayout.MusicWidth(closedWidth), musicHeight),
            CompactActivity.MusicMinimal => (ClosedLayout.MusicWidth(closedWidth), closedHeight),
            CompactActivity.MusicLyrics => (ClosedLayout.MusicWidth(closedWidth) + 30, musicHeight + lyricsHeight),
            CompactActivity.Prayer => (closedWidth + 64, closedHeight),
            _ => (closedWidth, closedHeight),
        };
        var factor = Math.Min(scale, 1.15);
        // A tall pill with lyrics keeps the music pill's corners instead of turning into a capsule.
        var round = Math.Min(height, musicHeight) * factor / 2 * Math.Clamp(m.CornerCurve, 0.4, 1);
        return new(width * scale, height * factor, round);
    }

    private static double Mix(double from, double to, double amount) => from + ((to - from) * amount);
}
