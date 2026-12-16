using NovaIsland.Core.Settings;

namespace NovaIsland.Core.Music;

/// <summary>Size of the lyrics strip under the music pill, from the font size and number of lines.</summary>
public static class LyricsLayout
{
    private const double LineSpacing = 1.4;
    private const double NextLineScale = 0.86;
    private const double Padding = 14;

    public static double StripHeight(LyricsLines lines, double fontSize)
    {
        var size = Math.Clamp(fontSize, 12, 20);
        var current = size * LineSpacing;
        var next = lines == LyricsLines.CurrentAndNext ? size * NextLineScale * LineSpacing : 0;
        return Math.Round(current + next + Padding);
    }
}
