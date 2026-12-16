using System.Globalization;
using NovaIsland.Core.Mvvm;

namespace NovaIsland.Core.Music;

public sealed record SampleTrack(string Title, string Artist, IReadOnlyList<LyricLine> Lyrics);

public sealed record LyricRow(TimeSpan Start, string Text, bool IsCurrent, bool IsPast);

/// <summary>
/// There is no media integration yet. The only content is an explicit, labelled preview with made-up tracks, so
/// the layout, controls and artwork colours can be tried.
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

    private bool _isPreview;
    private bool _isPlaying;
    private int _track;
    private TimeSpan _position;
    private IReadOnlyList<LyricRow> _rows = [];

    public MusicViewModel()
    {
        StartPreviewCommand = new RelayCommand(() => SetPreview(true));
        StopPreviewCommand = new RelayCommand(() => SetPreview(false));
        PlayPauseCommand = new RelayCommand(() => IsPlaying = !IsPlaying);
        NextCommand = new RelayCommand(() => ChangeTrack(_track + 1));
        PreviousCommand = new RelayCommand(() => ChangeTrack(_track - 1));
        BuildRows();
    }

    public RelayCommand StartPreviewCommand { get; }

    public RelayCommand StopPreviewCommand { get; }

    public RelayCommand PlayPauseCommand { get; }

    public RelayCommand NextCommand { get; }

    public RelayCommand PreviousCommand { get; }

    public bool IsPreview { get => _isPreview; private set => Set(ref _isPreview, value); }

    public bool IsPlaying { get => _isPlaying; set => Set(ref _isPlaying, value && IsPreview); }

    public int TrackIndex { get => _track; private set => Set(ref _track, value); }

    public static int TrackCount => Tracks.Length;

    public string Title => Tracks[_track].Title;

    public string Artist => Tracks[_track].Artist;

    public double DurationSeconds => SampleDuration.TotalSeconds;

    public double PositionSeconds
    {
        get => _position.TotalSeconds;
        set => MoveTo(TimeSpan.FromSeconds(Math.Clamp(value, 0, DurationSeconds)));
    }

    public string PositionText => Format(_position);

    public string DurationText => Format(SampleDuration);

    public int CurrentIndex => LyricsTimeline.IndexAt(Tracks[_track].Lyrics, _position);

    public IReadOnlyList<LyricRow> Rows { get => _rows; private set => Set(ref _rows, value); }

    public void Advance(TimeSpan elapsed)
    {
        if (IsPlaying)
        {
            MoveTo(TimeSpan.FromTicks((_position + elapsed).Ticks % SampleDuration.Ticks));
        }
    }

    public void Seek(TimeSpan position) => MoveTo(position);

    private static LyricLine[] Lines(params string[] texts) =>
        [.. texts.Select((text, i) => new LyricLine(TimeSpan.FromSeconds(i * 6), text))];

    private static string Format(TimeSpan time) => time.ToString(@"m\:ss", CultureInfo.InvariantCulture);

    private void SetPreview(bool on)
    {
        IsPreview = on;
        ChangeTrack(0);
        IsPlaying = on;
    }

    private void ChangeTrack(int index)
    {
        TrackIndex = (index + Tracks.Length) % Tracks.Length;
        _position = TimeSpan.Zero;
        Raise(nameof(Title));
        Raise(nameof(Artist));
        Raise(nameof(PositionSeconds));
        Raise(nameof(PositionText));
        BuildRows();
        Raise(nameof(CurrentIndex));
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
        }
    }

    private void BuildRows()
    {
        var current = CurrentIndex;
        Rows = [.. Tracks[_track].Lyrics.Select((l, i) => new LyricRow(l.Start, l.Text, i == current, i < current))];
    }
}
