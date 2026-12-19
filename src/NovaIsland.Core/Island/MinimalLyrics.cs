using NovaIsland.Core.Music;
using NovaIsland.Core.Settings;

namespace NovaIsland.Core.Island;

/// <summary>What the minimal lyrics pill is showing.</summary>
public enum MinimalMode
{
    /// <summary>Nothing playing.</summary>
    None,

    /// <summary>The line being sung.</summary>
    Line,

    /// <summary>Synced lyrics exist but no line is active yet (intro, instrumental gap).</summary>
    Gap,

    /// <summary>The lookup is running.</summary>
    Searching,

    /// <summary>A short status such as "Lirik tidak tersedia".</summary>
    Status,

    /// <summary>Title and artist, when lyrics are hidden or the user prefers that over a status.</summary>
    Title,

    /// <summary>Only the small mark.</summary>
    Mark,
}

public readonly record struct MinimalDisplay(MinimalMode Mode, string Text, bool Paused)
{
    public static readonly MinimalDisplay Empty = new(MinimalMode.None, "", false);
}

/// <summary>Decides the content of the minimal lyrics pill. Pure, so every state can be tested.</summary>
public static class MinimalLyrics
{
    public static MinimalDisplay Compute(MusicViewModel music, AppSettings settings)
    {
        if (!music.HasMedia)
        {
            return MinimalDisplay.Empty;
        }

        var paused = !music.IsPlaying;
        if (!settings.ShowLyrics)
        {
            return new(MinimalMode.Title, TitleText(music), paused);
        }

        if (music.HasLyrics)
        {
            var line = music.CurrentLine;
            return string.IsNullOrWhiteSpace(line)
                ? new(MinimalMode.Gap, "", paused)
                : new(MinimalMode.Line, line.Trim(), paused);
        }

        if (music.LyricsSearching)
        {
            return new(MinimalMode.Searching, "", paused);
        }

        return settings.LyricsNotFound switch
        {
            LyricsNotFound.Title => new(MinimalMode.Title, TitleText(music), paused),
            LyricsNotFound.Idle => new(MinimalMode.Mark, "", paused),
            _ => new(MinimalMode.Status, music.LyricsFailed ? "Lirik gagal dimuat" : "Lirik tidak tersedia", paused),
        };
    }

    private static string TitleText(MusicViewModel music) =>
        string.IsNullOrWhiteSpace(music.Artist) ? music.Title : $"{music.Title} · {music.Artist}";
}
