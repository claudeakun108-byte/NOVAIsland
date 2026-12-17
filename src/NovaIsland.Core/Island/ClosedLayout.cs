using NovaIsland.Core.Settings;

namespace NovaIsland.Core.Island;

/// <summary>What the closed pill shows after the user's choices and the room available.</summary>
public sealed record ClosedContent(bool Artwork, bool Title, bool Artist, bool Clock, bool Visualizer, double TextWidth);

public static class ClosedLayout
{
    private const double Padding = 20;
    private const double ArtworkWidth = 38;
    private const double ControlWidth = 40;
    private const double VisualizerWidth = 32;
    private const double ClockWidth = 56;
    private const double MinTitle = 70;
    private const double MinArtist = 110;

    /// <summary>Width of the pill while music plays; it grows a little with the idle width.</summary>
    public static double MusicWidth(double closedWidth) => Math.Round(Math.Clamp(closedWidth * 1.45, 260, 380));

    /// <summary>
    /// Keeps what the user asked for while it fits. When room runs out the clock goes first, then the
    /// visualizer, then the artist, then the artwork; the title and the play button always stay.
    /// </summary>
    public static ClosedContent Music(double width, AppSettings settings)
    {
        bool artwork = settings.ShowArtwork, artist = settings.ShowArtist, clock = settings.ShowClock, visualizer = settings.ShowVisualizer;
        var title = settings.ShowTitle;
        double Text() => width - Padding - ControlWidth - (artwork ? ArtworkWidth : 0) - (visualizer ? VisualizerWidth : 0) - (clock ? ClockWidth : 0);

        if (clock && Text() < MinArtist) { clock = false; }
        if (visualizer && Text() < MinArtist) { visualizer = false; }
        if (artist && Text() < MinArtist) { artist = false; }
        if (artwork && Text() < MinTitle) { artwork = false; }
        return new ClosedContent(artwork, title || !artist, artist, clock, visualizer, Math.Max(0, Text()));
    }

    /// <summary>The idle pill: the mark, and the clock only when the user chose that and it fits.</summary>
    public static bool IdleClock(double width, AppSettings settings) =>
        settings.IdleStyle == IdleStyle.Clock && settings.ShowClock && width >= 140;
}
