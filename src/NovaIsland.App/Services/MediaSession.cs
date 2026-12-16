using System.IO;
using System.Windows.Media.Imaging;
using NovaIsland.Core.Logging;
using NovaIsland.Core.Music;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace NovaIsland.App.Services;

/// <summary>
/// Reads the media session Windows treats as current (the one behind the volume flyout and lock screen) and
/// controls it. It reacts to Windows' change events, with no polling; bursts of events are merged into one
/// reading. The callback runs on a background thread.
/// </summary>
public sealed class MediaSession : IMediaController, IDisposable
{
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(150);
    private const long MaxArtworkBytes = 6 * 1024 * 1024;

    private readonly FileLogger _log;
    private readonly Action<MediaSnapshot?, BitmapSource?> _changed;
    private readonly SemaphoreSlim _reading = new(1, 1);
    private readonly Timer _debounce;
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private string _artworkIdentity = "";
    private BitmapSource? _artwork;
    private bool _disposed;

    public MediaSession(FileLogger log, Action<MediaSnapshot?, BitmapSource?> changed)
    {
        _log = log;
        _changed = changed;
        _debounce = new Timer(_ => _ = ReadAsync(), null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>False when Windows would not give access to media sessions; the pill then simply stays idle.</summary>
    public bool IsAvailable { get; private set; }

    public async Task StartAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += OnCurrentSessionChanged;
            IsAvailable = true;
            Attach(_manager.GetCurrentSession());
            _log.Info("Media session access is available");
            Schedule();
        }
        catch (Exception e)
        {
            IsAvailable = false;
            _log.Error("Media sessions are not available; automatic music detection is off", e);
        }
    }

    /// <summary>Reads again, e.g. after the computer woke from sleep.</summary>
    public void Refresh()
    {
        if (IsAvailable)
        {
            Attach(_manager?.GetCurrentSession());
            Schedule();
        }
    }

    public Task<bool> TogglePlayPauseAsync() => Run(s => s.TryTogglePlayPauseAsync(), "play/pause");

    public Task<bool> NextAsync() => Run(s => s.TrySkipNextAsync(), "next");

    public Task<bool> PreviousAsync() => Run(s => s.TrySkipPreviousAsync(), "previous");

    public Task<bool> SeekAsync(TimeSpan position) => Run(s =>
    {
        var start = s.GetTimelineProperties().StartTime;
        return s.TryChangePlaybackPositionAsync((start + position).Ticks);
    }, "seek");

    public void Dispose()
    {
        _disposed = true;
        _debounce.Dispose();
        Detach();
        if (_manager is not null)
        {
            _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
        }

        _reading.Dispose();
    }

    private async Task<bool> Run(Func<GlobalSystemMediaTransportControlsSession, Windows.Foundation.IAsyncOperation<bool>> command, string name)
    {
        try
        {
            var session = _session;
            if (session is null)
            {
                return false;
            }

            var accepted = await command(session);
            if (!accepted)
            {
                _log.Info($"Media command '{name}' was not accepted by the player");
            }

            return accepted;
        }
        catch (Exception e)
        {
            _log.Error($"Media command '{name}' failed", e);
            return false;
        }
    }

    private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, object args)
    {
        Attach(sender.GetCurrentSession());
        Schedule();
    }

    private void Attach(GlobalSystemMediaTransportControlsSession? session)
    {
        if (ReferenceEquals(session, _session))
        {
            return;
        }

        Detach();
        _session = session;
        if (session is not null)
        {
            session.MediaPropertiesChanged += OnChanged;
            session.PlaybackInfoChanged += OnChanged;
            session.TimelinePropertiesChanged += OnChanged;
        }
    }

    private void Detach()
    {
        if (_session is { } session)
        {
            session.MediaPropertiesChanged -= OnChanged;
            session.PlaybackInfoChanged -= OnChanged;
            session.TimelinePropertiesChanged -= OnChanged;
        }

        _session = null;
    }

    private void OnChanged(GlobalSystemMediaTransportControlsSession sender, object args) => Schedule();

    private void Schedule()
    {
        if (!_disposed)
        {
            _debounce.Change(Debounce, Timeout.InfiniteTimeSpan);
        }
    }

    private async Task ReadAsync()
    {
        if (_disposed || !await _reading.WaitAsync(0))
        {
            // A reading is already running; run once more afterwards so the newest state is not missed.
            if (!_disposed)
            {
                _debounce.Change(Debounce, Timeout.InfiniteTimeSpan);
            }

            return;
        }

        try
        {
            var session = _session;
            if (session is null)
            {
                _artworkIdentity = "";
                _artwork = null;
                _changed(null, null);
                return;
            }

            var properties = await session.TryGetMediaPropertiesAsync();
            var playback = session.GetPlaybackInfo();
            var timeline = session.GetTimelineProperties();

            var status = playback.PlaybackStatus switch
            {
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => MediaStatus.Playing,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused
                    or GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing
                    or GlobalSystemMediaTransportControlsSessionPlaybackStatus.Opened => MediaStatus.Paused,
                _ => MediaStatus.Stopped,
            };
            var kind = playback.PlaybackType switch
            {
                Windows.Media.MediaPlaybackType.Music => MediaKind.Music,
                Windows.Media.MediaPlaybackType.Video => MediaKind.Video,
                Windows.Media.MediaPlaybackType.Image => MediaKind.Image,
                _ => MediaKind.Unknown,
            };

            var duration = timeline.EndTime - timeline.StartTime;
            if (duration < TimeSpan.Zero)
            {
                duration = TimeSpan.Zero;
            }

            // Windows reports the position as of LastUpdatedTime; add the time that passed since while playing.
            var position = timeline.Position - timeline.StartTime;
            var rate = playback.PlaybackRate ?? 1.0;
            if (status == MediaStatus.Playing && timeline.LastUpdatedTime.Year > 2000)
            {
                var passed = DateTimeOffset.UtcNow - timeline.LastUpdatedTime;
                if (passed > TimeSpan.Zero && passed < TimeSpan.FromHours(12))
                {
                    position += TimeSpan.FromTicks((long)(passed.Ticks * rate));
                }
            }

            var controls = playback.Controls;
            var snapshot = new MediaSnapshot(
                MediaNames.App(session.SourceAppUserModelId),
                properties.Title ?? "",
                properties.Artist ?? "",
                properties.AlbumTitle ?? "",
                status,
                kind,
                position < TimeSpan.Zero ? TimeSpan.Zero : position,
                duration,
                rate,
                controls.IsPauseEnabled || controls.IsPlayEnabled,
                controls.IsNextEnabled,
                controls.IsPreviousEnabled,
                controls.IsPlaybackPositionEnabled);

            if (snapshot.IsShownAsMusic && properties.Thumbnail is { } thumbnail
                && (_artwork is null || _artworkIdentity != snapshot.Identity))
            {
                _artwork = await LoadArtworkAsync(thumbnail);
                _artworkIdentity = snapshot.Identity;
            }
            else if (_artworkIdentity != snapshot.Identity)
            {
                _artwork = null;
                _artworkIdentity = snapshot.Identity;
            }

            _changed(snapshot, _artwork);
        }
        catch (Exception e)
        {
            _log.Error("Could not read the media session", e);
        }
        finally
        {
            _reading.Release();
        }
    }

    private async Task<BitmapSource?> LoadArtworkAsync(IRandomAccessStreamReference reference)
    {
        try
        {
            using var stream = await reference.OpenReadAsync();
            if (stream.Size is 0 or > MaxArtworkBytes)
            {
                return null;
            }

            var memory = new MemoryStream((int)stream.Size);
            await using (var input = stream.AsStreamForRead())
            {
                await input.CopyToAsync(memory);
            }

            memory.Position = 0;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 360;
            bitmap.StreamSource = memory;
            bitmap.EndInit();
            bitmap.Freeze(); // usable from the UI thread
            return bitmap;
        }
        catch (Exception e)
        {
            _log.Error("Artwork could not be read", e);
            return null;
        }
    }
}
