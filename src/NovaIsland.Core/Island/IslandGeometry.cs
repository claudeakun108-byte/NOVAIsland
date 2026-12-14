namespace NovaIsland.Core.Island;

public readonly record struct IslandShape(double Width, double Height, double Radius);

public static class IslandGeometry
{
    public static readonly IslandShape Compact = new(148, 36, 18);
    public static readonly IslandShape Expanded = new(360, 236, 28);

    /// <summary>Fixed size of the transparent host window; it must fit the expanded shape, shadow and overshoot.</summary>
    public const double HostWidth = 420;
    public const double HostHeight = 284;

    /// <summary>Progress 0 is compact and 1 is expanded. A spring may briefly exceed that range.</summary>
    public static IslandShape At(double progress) => new(
        Lerp(Compact.Width, Expanded.Width, progress),
        Lerp(Compact.Height, Expanded.Height, progress),
        Lerp(Compact.Radius, Expanded.Radius, Math.Clamp(progress, 0, 1)));

    /// <summary>Compact content is gone by 30% progress; panel content appears after 45%.</summary>
    public static double CompactOpacity(double progress) => Math.Clamp(1 - (progress / 0.3), 0, 1);

    public static double PanelOpacity(double progress) => Math.Clamp((progress - 0.45) / 0.45, 0, 1);

    private static double Lerp(double from, double to, double amount) => from + ((to - from) * amount);
}
