namespace NovaIsland.Core.Music;

public enum LyricsStatus
{
    /// <summary>No song, or nothing asked yet.</summary>
    None,

    Searching,

    Found,

    /// <summary>Looked, and there is nothing usable. Not searched again until the user asks.</summary>
    Unavailable,

    /// <summary>The lookup could not be completed (offline, timeout, rate limit). Tried again next time; not remembered.</summary>
    Error,
}

public sealed record LyricsQuery(string Title, string Artist, string Album, TimeSpan Duration)
{
    public string Key => TrackInfo.KeyOf(Artist, Title);
}

public sealed record LyricsResult(LyricsStatus Status, LyricsDocument? Document, string Source, string? Message = null)
{
    public static LyricsResult Missing(string source, string? message = null) => new(LyricsStatus.Unavailable, null, source, message);

    public static LyricsResult Failed(string source, string message) => new(LyricsStatus.Error, null, source, message);
}

/// <summary>
/// A source of lyrics. New sources (a licensed service, tags inside the file) are added by implementing this and
/// passing it to <see cref="LyricsService"/>; nothing in the UI changes.
/// </summary>
public interface ILyricsProvider
{
    string Name { get; }

    /// <summary>Returns null when this provider has nothing for the song, so the next one is tried.</summary>
    Task<LyricsResult?> FindAsync(LyricsQuery query, CancellationToken cancellation);
}

/// <summary>
/// Asks the providers in order and remembers every answer, including "nothing found", so a song is looked up once.
/// </summary>
public sealed class LyricsService(IReadOnlyList<ILyricsProvider> providers)
{
    private const int MaxCached = 64;

    private readonly Dictionary<string, LyricsResult> _cache = [];

    public int Lookups { get; private set; }

    public async Task<LyricsResult> GetAsync(LyricsQuery query, bool refresh = false, CancellationToken cancellation = default)
    {
        var key = query.Key;
        if (!refresh && _cache.TryGetValue(key, out var known))
        {
            return known;
        }

        Lookups++;
        LyricsResult? best = null;
        foreach (var provider in providers)
        {
            try
            {
                var result = await provider.FindAsync(query, cancellation).ConfigureAwait(true);
                if (result is null)
                {
                    continue;
                }

                if (result.Status == LyricsStatus.Found)
                {
                    best = result;
                    break;
                }

                // A failure of one provider must not hide "nothing found" from another, but a real answer beats a failure.
                if (best is null || (best.Status == LyricsStatus.Error && result.Status != LyricsStatus.Error))
                {
                    best = result;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                best ??= LyricsResult.Failed(provider.Name, e.Message);
            }
        }

        best ??= LyricsResult.Missing("-");
        if (_cache.Count >= MaxCached)
        {
            _cache.Clear();
        }

        // A failed lookup (offline, rate limit) is not remembered, so the next song start or refresh tries again.
        if (best.Status != LyricsStatus.Error)
        {
            _cache[key] = best;
        }

        return best;
    }

    public void Forget(string key) => _cache.Remove(key);
}
