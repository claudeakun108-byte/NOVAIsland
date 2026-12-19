using System.Globalization;
using NovaIsland.Core.Mvvm;

namespace NovaIsland.Core.Music;

public sealed record SampleTrack(string Title, string Artist, IReadOnlyList<LyricLine> Lyrics);

public sealed record LyricRow(TimeSpan Start, string Text, bool IsCurrent, bool IsPast);

/// <summary>
/// What the music pages show: the real Windows media session when there is one, otherwise nothing, unless the
/// user switches on the labelled preview with made-up tracks to try the layout.
/// </summary>
public sealed class MusicViewModel : ObservableObject
{
    private static readonly TimeSpan SampleDuration = TimeSpan.FromSeconds(36);

    private static readonly SampleTrack[] Tracks =
    [
        new("Senja Contoh", "Artis contoh", Lines(
            "Ini baris contoh pertama", "Baris aktif menyala dengan jelas", "Baris lain dibuat lebih redup",
            "Lirik bergulir mengikuti waktu", "Ketuk sebuah baris untuk melompat", "Lirik asli hadir di tahap 1B")),
        new("Hutan Contoh", "Artis contoh", Lines(
            "Warna kaca mengikuti gambar album", "Hijau untuk lagu contoh ini", "Aksen dan progress ikut berubah",
            "Teks tetap putih dan terbaca", "Semua data di sini buatan", "Belum ada pemutar yang dibaca")),
        new("Bara Contoh", "Artis contoh", Lines(
            "Lagu contoh ketiga berwarna hangat", "Tombol berikutnya mengganti lagu", "Gambar album juga buatan",
            "Jingga lembut di belakang artwork", "Setelah habis, mulai lagi", "Sampai jumpa di tahap 1B")),
    ];

    private static readonly TimeSpan SeekTolerance = TimeSpan.FromSeconds(1.5);

    private bool _isPreview;
    private bool _isPlaying;
    private int _track;
    private TimeSpan _position;
    private IReadOnlyList<LyricRow> _rows = [];

    // Live media from the Windows session.
    private bool _isLive;
    private MediaSnapshot? _live;
    private string _liveIdentity = "";
    private TrackInfo? _liveTrack;
    private IMediaController? _controller;
    private double _rate = 1;

    // Lyrics of whatever is shown now.
    private IReadOnlyList<LyricLine> _lines = [];
    private bool _lyricsSynced;
    private LyricsStatus _lyricsStatus;
    private string _lyricsSource = "";
    private string? _lyricsMessage;

    public MusicViewModel()
    {
        StartPreviewCommand = new RelayCommand(() => SetPreview(true));
        StopPreviewCommand = new RelayCommand(() => SetPreview(false));
        PlayPauseCommand = new RelayCommand(() => Control(c => c.TogglePlayPauseAsync(), () => IsPlaying = !IsPlaying), () => !IsLive || _live?.CanPause == true);
        NextCommand = new RelayCommand(() => Control(c => c.NextAsync(), () => ChangeTrack(_track + 1)), () => !IsLive || _live?.CanNext == true);
        PreviousCommand = new RelayCommand(() => Control(c => c.PreviousAsync(), () => ChangeTrack(_track - 1)), () => !IsLive || _live?.CanPrevious == true);
        LoadLrcCommand = new RelayCommand(() => LoadLrcRequested?.Invoke(), () => IsLive && _liveTrack is not null);
        SearchLyricsAgainCommand = new RelayCommand(() => RescanRequested?.Invoke(), () => IsLive && _liveTrack is not null);
        BuildRows();
    }

    /// <summary>A different song started; lyrics should be looked up for it.</summary>
    public event Action<TrackInfo>? TrackChanged;

    /// <summary>The user asked to pick an .lrc file for the current song.</summary>
    public event Action? LoadLrcRequested;

    /// <summary>The user asked to look for lyrics again for the current song.</summary>
    public event Action? RescanRequested;

    public RelayCommand StartPreviewCommand { get; }

    public RelayCommand StopPreviewCommand { get; }

    public RelayCommand PlayPauseCommand { get; }

    public RelayCommand NextCommand { get; }

    public RelayCommand PreviousCommand { get; }

    public RelayCommand LoadLrcCommand { get; }

    public RelayCommand SearchLyricsAgainCommand { get; }

    /// <summary>Made-up sample data the user switched on, always labelled as such.</summary>
    public bool IsPreview { get => _isPreview; private set { if (Set(ref _isPreview, value)) { Raise(nameof(HasMedia)); } } }

    /// <summary>A real media session is being shown.</summary>
    public bool IsLive { get => _isLive; private set { if (Set(ref _isLive, value)) { Raise(nameof(HasMedia)); } } }

    /// <summary>Something is shown, real or sample; false means the pill is idle.</summary>
    public bool HasMedia => IsPreview || IsLive;

    public bool IsPlaying
    {
        get => _isPlaying;
        set
        {
            if (!IsLive)
            {
                Set(ref _isPlaying, value && IsPreview);
            }
        }
    }

    public int TrackIndex { get => _track; private set => Set(ref _track, value); }

    public static int TrackCount => Tracks.Length;

    public string Title => IsLive ? (_live!.HasTitle ? _live.Title : "Media tanpa judul") : Tracks[_track].Title;

    public string Artist => IsLive ? (string.IsNullOrWhiteSpace(_live!.Artist) ? _live.App : _live.Artist) : Tracks[_track].Artist;

    /// <summary>Player the audio comes from, e.g. the app's identifier; empty for the sample.</summary>
    public string AppName => IsLive ? _live!.App : "";

    /// <summary>Picture of the song, set by the app layer; opaque here so the core has no UI types.</summary>
    public object? Artwork { get => _artwork; private set => Set(ref _artwork, value); }

    private object? _artwork;

    public bool CanSeek => IsLive ? _live!.CanSeek && _live.Duration > TimeSpan.Zero : IsPreview;

    public TimeSpan Duration => IsLive ? _live!.Duration : SampleDuration;

    public double DurationSeconds => Math.Max(1, Duration.TotalSeconds);

    public double PositionSeconds
    {
        get => _position.TotalSeconds;
        set
        {
            var target = TimeSpan.FromSeconds(Math.Clamp(double.IsNaN(value) ? 0 : value, 0, DurationSeconds));
            // The slider also writes back what the timer showed; only a real jump is a request to seek.
            if (!IsLive || (CanSeek && (target - _position).Duration() > SeekTolerance))
            {
                Seek(target);
            }
        }
    }

    public string PositionText => Format(_position);

    public string DurationText => Format(Duration);

    public int CurrentIndex => _lyricsSynced ? LyricsTimeline.IndexAt(_lines, _position) : -1;

    public IReadOnlyList<LyricRow> Rows { get => _rows; private set => Set(ref _rows, value); }

    public bool HasLyrics => _lines.Count > 0 && _lyricsSynced;

    public LyricsStatus LyricsStatus { get => _lyricsStatus; private set { if (Set(ref _lyricsStatus, value)) { Raise(nameof(LyricsUnavailable)); Raise(nameof(LyricsStatusText)); Raise(nameof(LyricsFailed)); Raise(nameof(LyricsSearching)); } } }

    /// <summary>The lookup finished and found nothing usable for a real song.</summary>
    public bool LyricsUnavailable => IsLive && _lyricsStatus is LyricsStatus.Unavailable or LyricsStatus.Error;

    /// <summary>The lookup could not finish (offline, timeout, rate limit), as opposed to "nothing found".</summary>
    public bool LyricsFailed => IsLive && _lyricsStatus == LyricsStatus.Error;

    public bool LyricsSearching => IsLive && _lyricsStatus == LyricsStatus.Searching;

    public string LyricsSource { get => _lyricsSource; private set { if (Set(ref _lyricsSource, value)) { Raise(nameof(LyricsStatusText)); } } }

    /// <summary>Short lyric status for the expanded panel; empty when there is nothing worth saying.</summary>
    public string LyricsStatusText =>
        !IsLive ? ""
        : LyricsSearching ? "Mencari lirik…"
        : HasLyrics ? (string.IsNullOrWhiteSpace(_lyricsSource) ? "Lirik tersedia" : $"Lirik · {_lyricsSource}")
        : LyricsFailed ? "Lirik gagal dimuat"
        : LyricsUnavailable ? "Lirik tidak tersedia"
        : "";

    /// <summary>Why lyrics are missing, when the provider knows (invalid file, empty, not found).</summary>
    public string? LyricsMessage { get => _lyricsMessage; private set => Set(ref _lyricsMessage, value); }

    public string CurrentLine => TextAt(CurrentIndex);

    public string NextLine => TextAt(CurrentIndex + 1);

    /// <summary>The track the lyrics were requested for, null for the sample or no song.</summary>
    public TrackInfo? CurrentTrack => _liveTrack;

    public void AttachController(IMediaController? controller) => _controller = controller;

    public void SetArtwork(object? artwork) => Artwork = artwork;

    /// <summary>
    /// Takes the newest reading of the Windows media session; null or an unusable session means idle.
    /// A new song resets the position and the lyrics and asks for the new lyrics once.
    /// </summary>
    public void ApplyMedia(MediaSnapshot? snapshot)
    {
        if (snapshot is null || !snapshot.IsShownAsMusic)
        {
            StopLive();
            return;
        }

        if (IsPreview)
        {
            SetPreview(false); // a real song replaces the sample
        }

        var changed = !IsLive || snapshot.Identity != _liveIdentity;
        _live = snapshot;
        _rate = snapshot.Rate > 0 ? snapshot.Rate : 1;
        _isPlaying = snapshot.Status == MediaStatus.Playing;
        _position = Clamp(snapshot.Position, snapshot.Duration);
        IsLive = true;

        if (changed)
        {
            _liveIdentity = snapshot.Identity;
            _liveTrack = snapshot.HasTitle
                ? new TrackInfo(TrackInfo.KeyOf(snapshot.Artist, snapshot.Title), snapshot.Title, snapshot.Artist, snapshot.Album, snapshot.Duration)
                : null;
            SetLines([], false, _liveTrack is null ? LyricsStatus.Unavailable : LyricsStatus.Searching, "", _liveTrack is null ? "Media ini tidak punya judul" : null);
        }

        RaiseAll();
        if (changed && _liveTrack is not null)
        {
            TrackChanged?.Invoke(_liveTrack);
        }
    }

    /// <summary>Delivers lyrics; ignored when the song changed while the lookup ran.</summary>
    public void SetLyrics(string trackKey, LyricsResult result)
    {
        if (_liveTrack is null || _liveTrack.Key != trackKey)
        {
            return;
        }

        if (result.Status == LyricsStatus.Found && result.Document is { IsSynced: true, Lines.Count: > 0 } document)
        {
            SetLines(document.Lines, true, LyricsStatus.Found, result.Source, null);
        }
        else
        {
            SetLines([], false, result.Status == LyricsStatus.Error ? LyricsStatus.Error : LyricsStatus.Unavailable, result.Source, result.Message);
        }

        Raise(nameof(CurrentLine));
        Raise(nameof(NextLine));
    }

    public void MarkSearching()
    {
        if (_liveTrack is not null)
        {
            SetLines([], false, LyricsStatus.Searching, "", null);
        }
    }

    public void Advance(TimeSpan elapsed)
    {
        if (!IsPlaying)
        {
            return;
        }

        if (IsLive)
        {
            MoveTo(Clamp(_position + TimeSpan.FromTicks((long)(elapsed.Ticks * _rate)), _live!.Duration));
        }
        else
        {
            MoveTo(TimeSpan.FromTicks((_position + elapsed).Ticks % SampleDuration.Ticks));
        }
    }

    public void Seek(TimeSpan position)
    {
        if (IsLive)
        {
            if (!CanSeek)
            {
                return;
            }

            MoveTo(Clamp(position, _live!.Duration));
            Control(c => c.SeekAsync(position), () => { });
            return;
        }

        MoveTo(position);
    }

    private static TimeSpan Clamp(TimeSpan position, TimeSpan duration)
    {
        if (position < TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        return duration > TimeSpan.Zero && position > duration ? duration : position;
    }

    private string TextAt(int index) => index >= 0 && index < _lines.Count ? _lines[index].Text : "";

    private void Control(Func<IMediaController, Task<bool>> live, Action preview)
    {
        if (!IsLive)
        {
            preview();
            return;
        }

        if (_controller is { } controller)
        {
            _ = Task.Run(() => live(controller)); // result is logged by the controller itself
        }
    }

    private void StopLive()
    {
        if (!IsLive)
        {
            return;
        }

        IsLive = false;
        _live = null;
        _liveTrack = null;
        _liveIdentity = "";
        _isPlaying = false;
        _position = TimeSpan.Zero;
        Artwork = null;
        SetLines([], false, LyricsStatus.None, "", null);
        RaiseAll();
    }

    private void SetLines(IReadOnlyList<LyricLine> lines, bool synced, LyricsStatus status, string source, string? message)
    {
        _lines = lines;
        _lyricsSynced = synced;
        LyricsStatus = status;
        LyricsSource = source;
        LyricsMessage = message;
        BuildRows();
        Raise(nameof(HasLyrics));
        Raise(nameof(LyricsStatusText));
        Raise(nameof(CurrentIndex));
        Raise(nameof(CurrentLine));
        Raise(nameof(NextLine));
    }

    private void RaiseAll()
    {
        Raise(nameof(Title));
        Raise(nameof(Artist));
        Raise(nameof(AppName));
        Raise(nameof(IsPlaying));
        Raise(nameof(Duration));
        Raise(nameof(DurationSeconds));
        Raise(nameof(DurationText));
        Raise(nameof(CanSeek));
        Raise(nameof(PositionSeconds));
        Raise(nameof(PositionText));
        Raise(nameof(CurrentIndex));
        Raise(nameof(CurrentLine));
        Raise(nameof(NextLine));
        Raise(nameof(CurrentTrack));
        PlayPauseCommand.RaiseCanExecuteChanged();
        NextCommand.RaiseCanExecuteChanged();
        PreviousCommand.RaiseCanExecuteChanged();
        LoadLrcCommand.RaiseCanExecuteChanged();
        SearchLyricsAgainCommand.RaiseCanExecuteChanged();
    }

    private static LyricLine[] Lines(params string[] texts) =>
        [.. texts.Select((text, i) => new LyricLine(TimeSpan.FromSeconds(i * 6), text))];

    private static string Format(TimeSpan time) => time.TotalHours >= 1
        ? time.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
        : time.ToString(@"m\:ss", CultureInfo.InvariantCulture);

    private void SetPreview(bool on)
    {
        if (on && IsLive)
        {
            return; // never mix sample data into a real song
        }

        IsPreview = on;
        _track = 0;
        Raise(nameof(TrackIndex));
        _position = TimeSpan.Zero;
        if (on)
        {
            SetLines(Tracks[0].Lyrics, true, LyricsStatus.Found, "Contoh", null);
        }
        else
        {
            SetLines([], false, LyricsStatus.None, "", null);
        }

        _isPlaying = on;
        RaiseAll();
    }

    private void ChangeTrack(int index)
    {
        TrackIndex = (index + Tracks.Length) % Tracks.Length;
        _position = TimeSpan.Zero;
        SetLines(Tracks[_track].Lyrics, true, LyricsStatus.Found, "Contoh", null);
        RaiseAll();
    }

    private void MoveTo(TimeSpan position)
    {
        var line = CurrentIndex;
        _position = position;
        Raise(nameof(PositionSeconds));
        Raise(nameof(PositionText));
        if (CurrentIndex != line)
        {
            BuildRows();
            Raise(nameof(CurrentIndex));
            Raise(nameof(CurrentLine));
            Raise(nameof(NextLine));
        }
    }

    private void BuildRows()
    {
        var current = CurrentIndex;
        Rows = [.. _lines.Select((l, i) => new LyricRow(l.Start, l.Text, i == current, i < current))];
    }
}
