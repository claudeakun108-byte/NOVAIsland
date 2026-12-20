namespace NovaIsland.Core.Visibility;

/// <summary>A rectangle in window pixels.</summary>
public readonly record struct HotZoneRect(int X, int Y, int Width, int Height);

/// <summary>
/// Size and place of the top-edge hot zone. The size is defined in DIPs and converted with the DPI of the monitor the
/// island is on, so it feels the same at 100% and 200% scaling; it is never a fixed physical size.
/// </summary>
public static class HotZoneGeometry
{
    public const double WidthDip = 160;
    public const double HeightDip = 3;
    public const double MaxWorkFraction = 0.25;
    public const int MinHeightPixels = 2;

    /// <summary>
    /// Hot zone relative to the host window: centred on the host (which is centred on the island), flush with the top.
    /// </summary>
    /// <param name="hostWidthPixels">Width of the host window in pixels.</param>
    /// <param name="workWidthPixels">Width of the monitor's work area in pixels.</param>
    /// <param name="dpi">DPI of that monitor (96 = 100%).</param>
    public static HotZoneRect Compute(int hostWidthPixels, int workWidthPixels, int dpi,
        double widthDip = WidthDip, double heightDip = HeightDip)
    {
        var scale = (dpi <= 0 ? 96 : dpi) / 96.0;
        var width = (int)Math.Round(widthDip * scale);
        width = Math.Min(width, (int)Math.Floor(workWidthPixels * MaxWorkFraction));
        width = Math.Max(1, Math.Min(width, hostWidthPixels));
        var height = Math.Max(MinHeightPixels, (int)Math.Ceiling(heightDip * scale));
        return new HotZoneRect((hostWidthPixels - width) / 2, 0, width, height);
    }
}
