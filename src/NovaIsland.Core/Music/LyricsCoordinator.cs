namespace NovaIsland.Core.Music;

/// <summary>
/// Looks lyrics up when a new song starts and hands the answer to the view model. A lookup that is still
/// running when the song changes is cancelled, and its late answer is ignored.
/// </summary>
public sealed class LyricsCoordinator : IDisposable
{
    private readonly MusicViewModel _music;
    private readonly LyricsService _service;
    private readonly Action<Exception>? _onError;
    private CancellationTokenSource? _running;

    public LyricsCoordinator(MusicViewModel music, LyricsService service, Action<Exception>? onError = null)
    {
        _music = music;
        _service = service;
        _onError = onError;
        music.TrackChanged += OnTrackChanged;
    }

    /// <summary>Completes when the most recent lookup has finished; for tests.</summary>
    public Task Idle { get; private set; } = Task.CompletedTask;

    /// <summary>Looks again for the current song, ignoring what was remembered for it.</summary>
    public void Refresh()
    {
        if (_music.CurrentTrack is { } track)
        {
            _music.MarkSearching();
            Idle = LookUp(track, refresh: true);
        }
    }

    public void Dispose()
    {
        _music.TrackChanged -= OnTrackChanged;
        _running?.Cancel();
        _running?.Dispose();
    }

    private void OnTrackChanged(TrackInfo track) => Idle = LookUp(track, refresh: false);

    private async Task LookUp(TrackInfo track, bool refresh)
    {
        _running?.Cancel();
        _running?.Dispose();
        var source = _running = new CancellationTokenSource();
        try
        {
            var result = await _service.GetAsync(
                new LyricsQuery(track.Title, track.Artist, track.Album, track.Duration), refresh, source.Token).ConfigureAwait(true);
            if (!source.IsCancellationRequested)
            {
                _music.SetLyrics(track.Key, result);
            }
        }
        catch (OperationCanceledException)
        {
            // a newer song took over
        }
        catch (Exception e)
        {
            _onError?.Invoke(e);
            if (!source.IsCancellationRequested)
            {
                _music.SetLyrics(track.Key, LyricsResult.Missing("-", "Pencarian lirik gagal"));
            }
        }
    }
}
