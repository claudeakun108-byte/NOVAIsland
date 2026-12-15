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
}

public readonly record struct IslandShape(double Width, double Height, double Radius);

public static class IslandGeometry
{
    /// <summary>Fixed size of the transparent host window; it must fit every shape, shadow and overshoot.</summary>
    public const double HostWidth = 760;
    public const double HostHeight = 490;

    /// <summary>Gap between the top of the window and the island.</summary>
    public const double TopMargin = 8;

    public const double DefaultWidth = 600;

    public static IslandShape For(
        IslandState state,
        CompactActivity activity = CompactActivity.Idle,
        double compactScale = 1,
        double expandedWidth = DefaultWidth) => state switch
    {
        IslandState.Compact => Pill(activity, compactScale),
        IslandState.Home => new(expandedWidth, 244, 36),
        IslandState.Music => new(expandedWidth, 312, 36),
        IslandState.Lyrics => new(expandedWidth, 312, 36),
        IslandState.Prayer => new(expandedWidth, 300, 36),
        IslandState.System => new(expandedWidth, 252, 36),
        IslandState.Settings => new(expandedWidth, 420, 36),
        IslandState.Notification => new(360, 60, 30),
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    /// <summary>Progress may briefly exceed 1 while a spring overshoots.</summary>
    public static IslandShape Lerp(IslandShape from, IslandShape to, double progress) => new(
        Mix(from.Width, to.Width, progress),
        Mix(from.Height, to.Height, progress),
        Mix(from.Radius, to.Radius, Math.Clamp(progress, 0, 1)));

    private static IslandShape Pill(CompactActivity activity, double scale)
    {
        var width = activity switch
        {
            CompactActivity.Music => 300,
            CompactActivity.Prayer => 264,
            _ => 168,
        };
        var height = 40 * Math.Min(scale, 1.15);
        return new(width * scale, height, height / 2);
    }

    private static double Mix(double from, double to, double amount) => from + ((to - from) * amount);
}
