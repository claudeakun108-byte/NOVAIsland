namespace NovaIsland.Core.Island;

/// <summary>A rectangle in physical screen pixels. Coordinates can be negative on secondary monitors.</summary>
public readonly record struct PixelRect(int Left, int Top, int Width, int Height)
{
    public bool Contains(int x, int y) => x >= Left && x < Left + Width && y >= Top && y < Top + Height;
}

public static class Placement
{
    public static PixelRect TopCenter(PixelRect workArea, double logicalWidth, double logicalHeight, uint dpi)
    {
        var scale = dpi == 0 ? 1.0 : dpi / 96.0;
        var width = (int)Math.Ceiling(logicalWidth * scale);
        var height = (int)Math.Ceiling(logicalHeight * scale);
        return new PixelRect(workArea.Left + ((workArea.Width - width) / 2), workArea.Top, width, height);
    }

    public static int NextIndex(int current, int count) => count <= 0 ? 0 : (current + 1) % count;
}
