namespace NovaIsland.Core.Island;

public enum IslandState
{
    Compact,
    Home,
    Music,
    Lyrics,
    Prayer,
    Settings,
    Notification,
}

public readonly record struct IslandShape(double Width, double Height, double Radius);

public static class IslandGeometry
{
    /// <summary>Fixed size of the transparent host window; it must fit every shape, shadow and overshoot.</summary>
    public const double HostWidth = 720;
    public const double HostHeight = 300;

    /// <summary>Gap between the top of the window and the island.</summary>
    public const double TopMargin = 8;

    public static IslandShape For(IslandState state) => state switch
    {
        IslandState.Compact => new(304, 54, 27),
        IslandState.Home => new(660, 196, 34),
        IslandState.Music => new(584, 196, 34),
        IslandState.Lyrics => new(584, 214, 34),
        IslandState.Prayer => new(612, 224, 34),
        IslandState.Settings => new(560, 244, 34),
        IslandState.Notification => new(392, 70, 35),
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    /// <summary>Progress may briefly exceed 1 while a spring overshoots.</summary>
    public static IslandShape Lerp(IslandShape from, IslandShape to, double progress) => new(
        Mix(from.Width, to.Width, progress),
        Mix(from.Height, to.Height, progress),
        Mix(from.Radius, to.Radius, Math.Clamp(progress, 0, 1)));

    private static double Mix(double from, double to, double amount) => from + ((to - from) * amount);
}
