using NovaIsland.Core.Settings;

namespace NovaIsland.Core.Island;

/// <summary>A rectangle in physical screen pixels. Coordinates can be negative on secondary monitors.</summary>
public readonly record struct PixelRect(int Left, int Top, int Width, int Height)
{
    public bool Contains(int x, int y) => x >= Left && x < Left + Width && y >= Top && y < Top + Height;
}

public static class Placement
{
    /// <summary>
    /// The host window along the top of a work area, always kept inside it so the island can never end up
    /// off screen or under the taskbar.
    /// </summary>
    public static PixelRect Top(
        PixelRect workArea, double logicalWidth, double logicalHeight, uint dpi,
        IslandPosition position = IslandPosition.Center, double horizontalOffset = 0)
    {
        var scale = dpi == 0 ? 1.0 : dpi / 96.0;
        var width = Math.Min((int)Math.Ceiling(logicalWidth * scale), workArea.Width);
        var height = Math.Min((int)Math.Ceiling(logicalHeight * scale), workArea.Height);
        var centred = workArea.Left + ((workArea.Width - width) / 2);
        var left = position switch
        {
            IslandPosition.Left => workArea.Left,
            IslandPosition.Right => workArea.Left + workArea.Width - width,
            IslandPosition.Custom => centred + (int)Math.Round(horizontalOffset * scale),
            _ => centred,
        };
        left = Math.Clamp(left, workArea.Left, workArea.Left + workArea.Width - width);
        return new PixelRect(left, workArea.Top, width, height);
    }

    /// <summary>Gap between the top of the host window and the island.</summary>
    public static double TopInset(IslandPosition position, double verticalOffset) =>
        position == IslandPosition.Integrated ? verticalOffset : IslandGeometry.TopMargin + verticalOffset;

    /// <summary>The island touches the top edge, so its top corners are square.</summary>
    public static bool IsAttached(IslandPosition position, double verticalOffset) =>
        position == IslandPosition.Integrated && verticalOffset < 0.5;

    public static int NextIndex(int current, int count) => count <= 0 ? 0 : (current + 1) % count;
}
