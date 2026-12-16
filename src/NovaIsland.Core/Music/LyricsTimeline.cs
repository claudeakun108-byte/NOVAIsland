namespace NovaIsland.Core.Music;

public sealed record LyricLine(TimeSpan Start, string Text);

public static class LyricsTimeline
{
    /// <summary>Index of the line being sung, or -1 before the first one. Lines must be in time order.</summary>
    public static int IndexAt(IReadOnlyList<LyricLine> lines, TimeSpan position)
    {
        var low = 0;
        var high = lines.Count - 1;
        var found = -1;
        while (low <= high)
        {
            var middle = (low + high) / 2;
            if (lines[middle].Start <= position)
            {
                found = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return found;
    }
}
