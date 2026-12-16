namespace NovaIsland.Core.Music;

public enum MediaStatus
{
    Stopped,
    Paused,
    Playing,
}

/// <summary>What the media session says it is playing. Video and pictures are not shown as music.</summary>
public enum MediaKind
{
    Unknown,
    Music,
    Video,
    Image,
}

/// <summary>One reading of the active Windows media session.</summary>
public sealed record MediaSnapshot(
    string App,
    string Title,
    string Artist,
    string Album,
    MediaStatus Status,
    MediaKind Kind,
    TimeSpan Position,
    TimeSpan Duration,
    double Rate = 1,
    bool CanPause = true,
    bool CanNext = false,
    bool CanPrevious = false,
    bool CanSeek = false)
{
    /// <summary>
    /// Music players and sessions that do not say what they play are shown. Video and image sessions (a browser
    /// tab with a film, a slideshow) are not music, and a stopped session means nothing is playing any more.
    /// </summary>
    public bool IsShownAsMusic => Kind is MediaKind.Music or MediaKind.Unknown && Status != MediaStatus.Stopped;

    public bool HasTitle => !string.IsNullOrWhiteSpace(Title);

    /// <summary>Same song again? Used to reset the position and the lyrics when a new one starts.</summary>
    public string Identity => $"{Title.Trim()}|{Artist.Trim()}|{Album.Trim()}|{(int)Duration.TotalSeconds}";
}

public sealed record TrackInfo(string Key, string Title, string Artist, string Album, TimeSpan Duration)
{
    public static string KeyOf(string artist, string title) => $"{Normalise(artist)}|{Normalise(title)}";

    public static string Normalise(string text) =>
        string.Join(' ', (text ?? "").Trim().ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>Controls the media session. Each call says whether Windows accepted the command.</summary>
public interface IMediaController
{
    Task<bool> TogglePlayPauseAsync();

    Task<bool> NextAsync();

    Task<bool> PreviousAsync();

    Task<bool> SeekAsync(TimeSpan position);
}

public static class MediaNames
{
    /// <summary>A readable player name from the app id Windows reports ("Spotify.exe", "Microsoft.ZuneMusic_8wekyb3d8bbwe!App").</summary>
    public static string App(string? appId)
    {
        var id = (appId ?? "").Trim();
        if (id.Length == 0)
        {
            return "Pemutar media";
        }

        var bang = id.IndexOf('!');
        if (bang > 0)
        {
            id = id[..bang];
            var underscore = id.IndexOf('_');
            if (underscore > 0)
            {
                id = id[..underscore];
            }

            id = id[(id.LastIndexOf('.') + 1)..];
        }
        else if (id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            id = id[..^4];
        }

        return id.Length == 0 ? "Pemutar media" : id;
    }
}
