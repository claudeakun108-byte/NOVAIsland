using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace NovaIsland.Core.Music;

/// <summary>
/// Lyrics from LRCLIB (https://lrclib.net), a community-run, free lyrics database whose API needs no key.
/// Only the song's title, artist, album and length are sent. Results are kept in memory for the session by
/// <see cref="LyricsService"/>; nothing is written to disk and no lyrics are redistributed.
/// LRCLIB publishes no licence for the lyrics themselves (they are contributed by its users), so the feature is
/// switchable and the lyrics are only displayed to the person who is playing the song.
/// </summary>
public sealed class LrclibProvider : ILyricsProvider
{
    public const string DefaultEndpoint = "https://lrclib.net";

    private readonly HttpClient _http;
    private readonly Uri _endpoint;
    private readonly Func<bool> _enabled;
    private readonly Func<DateTime> _clock;
    private readonly TimeSpan _timeout;
    private DateTime _blockedUntil = DateTime.MinValue;

    public LrclibProvider(HttpClient http, Func<bool> enabled, string? endpoint = null, Func<DateTime>? clock = null, TimeSpan? timeout = null)
    {
        _timeout = timeout ?? TimeSpan.FromSeconds(8);
        _http = http;
        _enabled = enabled;
        _endpoint = new Uri((endpoint ?? DefaultEndpoint).TrimEnd('/') + "/");
        _clock = clock ?? (() => DateTime.UtcNow);
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
        {
            // LRCLIB asks clients to say who they are.
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("NovaIsland", "0.1"));
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("(+https://github.com/claudeakun108-byte/NOVAIsland)"));
        }
    }

    public string Name => "LRCLIB";

    /// <summary>Requests sent, for tests.</summary>
    public int Requests { get; private set; }

    public async Task<LyricsResult?> FindAsync(LyricsQuery query, CancellationToken cancellation)
    {
        if (!_enabled() || string.IsNullOrWhiteSpace(query.Title))
        {
            return null;
        }

        if (_clock() < _blockedUntil)
        {
            return LyricsResult.Failed(Name, "Layanan lirik membatasi permintaan; coba lagi sebentar lagi");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(_timeout);
        try
        {
            LyricsResult? plainOnly = null;
            foreach (var variant in MetadataNormaliser.Variants(query))
            {
                var found = await GetExactAsync(variant, timeout.Token).ConfigureAwait(false)
                    ?? await SearchAsync(variant, timeout.Token).ConfigureAwait(false);
                if (found is null)
                {
                    continue;
                }

                if (found.Status == LyricsStatus.Found)
                {
                    return found;
                }

                if (found.Status == LyricsStatus.Error)
                {
                    return found;
                }

                plainOnly ??= found;
            }

            return plainOnly;
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return LyricsResult.Failed(Name, "Layanan lirik tidak merespons (waktu habis)");
        }
        catch (HttpRequestException)
        {
            return LyricsResult.Failed(Name, "Tidak ada koneksi ke layanan lirik");
        }
        catch (JsonException)
        {
            return LyricsResult.Failed(Name, "Jawaban layanan lirik tidak dikenali");
        }
    }

    private async Task<LyricsResult?> GetExactAsync(LyricsQuery query, CancellationToken token)
    {
        var url = $"api/get?track_name={Uri.EscapeDataString(query.Title)}&artist_name={Uri.EscapeDataString(query.Artist)}";
        if (!string.IsNullOrWhiteSpace(query.Album))
        {
            url += $"&album_name={Uri.EscapeDataString(query.Album)}";
        }

        if (query.Duration.TotalSeconds >= 1)
        {
            url += $"&duration={(int)Math.Round(query.Duration.TotalSeconds)}";
        }

        using var response = await SendAsync(url, token).ConfigureAwait(false);
        if (response.Failure is { } failure)
        {
            return failure;
        }

        return response.Json is { ValueKind: JsonValueKind.Object } json ? ToResult(json) : null;
    }

    private async Task<LyricsResult?> SearchAsync(LyricsQuery query, CancellationToken token)
    {
        var url = $"api/search?track_name={Uri.EscapeDataString(query.Title)}&artist_name={Uri.EscapeDataString(query.Artist)}";
        using var response = await SendAsync(url, token).ConfigureAwait(false);
        if (response.Failure is { } failure)
        {
            return failure;
        }

        if (response.Json is not { ValueKind: JsonValueKind.Array } list)
        {
            return null;
        }

        var title = TrackInfo.Normalise(query.Title);
        var artist = TrackInfo.Normalise(query.Artist);
        LyricsResult? fallback = null;
        foreach (var item in list.EnumerateArray().Take(10))
        {
            if (TrackInfo.Normalise(Text(item, "trackName")) != title || TrackInfo.Normalise(Text(item, "artistName")) != artist)
            {
                continue;
            }

            if (query.Duration.TotalSeconds >= 1 && item.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number
                && Math.Abs(d.GetDouble() - query.Duration.TotalSeconds) > 5)
            {
                continue;
            }

            var result = ToResult(item);
            if (result?.Status == LyricsStatus.Found)
            {
                return result;
            }

            fallback ??= result;
        }

        return fallback;
    }

    private LyricsResult? ToResult(JsonElement json)
    {
        if (json.TryGetProperty("instrumental", out var instrumental) && instrumental.ValueKind == JsonValueKind.True)
        {
            return LyricsResult.Missing(Name, "Lagu instrumental, tidak ada lirik");
        }

        var synced = Text(json, "syncedLyrics");
        if (!string.IsNullOrWhiteSpace(synced))
        {
            var document = LrcParser.Parse(synced);
            if (document.IsSynced && document.Lines.Count > 0)
            {
                return new LyricsResult(LyricsStatus.Found, document, Name);
            }
        }

        return string.IsNullOrWhiteSpace(Text(json, "plainLyrics"))
            ? null
            : LyricsResult.Missing(Name, "Hanya lirik tanpa timestamp yang tersedia, jadi tidak bisa disinkronkan");
    }

    private async Task<Reply> SendAsync(string relative, CancellationToken token)
    {
        Requests++;
        var response = await _http.GetAsync(new Uri(_endpoint, relative), HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        try
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new Reply(null, null, response);
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests || response.StatusCode == HttpStatusCode.ServiceUnavailable)
            {
                var wait = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(response.StatusCode == HttpStatusCode.TooManyRequests ? 30 : 5);
                _blockedUntil = _clock() + TimeSpan.FromSeconds(Math.Clamp(wait.TotalSeconds, 1, 300));
                return new Reply(null, LyricsResult.Failed(Name, "Layanan lirik sedang membatasi permintaan"), response);
            }

            if (!response.IsSuccessStatusCode)
            {
                return new Reply(null, LyricsResult.Failed(Name, $"Layanan lirik menjawab {(int)response.StatusCode}"), response);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);
            return new Reply(document.RootElement.Clone(), null, response);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private static string Text(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private readonly record struct Reply(JsonElement? Json, LyricsResult? Failure, HttpResponseMessage Response) : IDisposable
    {
        public void Dispose() => Response.Dispose();
    }
}
