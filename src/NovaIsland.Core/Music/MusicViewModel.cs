using System.Globalization;
using NovaIsland.Core.Mvvm;

namespace NovaIsland.Core.Music;

/// <summary>
/// Stage 1A has no media integration. Until stage 1B the only content is an explicit, labelled preview with
/// made-up sample data, so the layout and controls can be tried.
/// </summary>
public sealed class MusicViewModel : ObservableObject
{
    private static readonly LyricLine[] SampleLines =
    [
        new(TimeSpan.FromSeconds(0), "Ini baris contoh pertama"),
        new(TimeSpan.FromSeconds(5), "Baris aktif menyala dengan lembut"),
        new(TimeSpan.FromSeconds(10), "Lirik bergeser mengikuti waktu"),
        new(TimeSpan.FromSeconds(15), "Baris berikutnya menunggu giliran"),
        new(TimeSpan.FromSeconds(20), "Lirik asli hadir di tahap 1B"),
        new(TimeSpan.FromSeconds(25), "Contoh ini lalu berulang lagi"),
    ];

    private static readonly TimeSpan SampleDuration = TimeSpan.FromSeconds(30);

    private bool _isPreview;
    private bool _isPlaying;
    private TimeSpan _position;

    public MusicViewModel()
    {
        StartPreviewCommand = new RelayCommand(() => SetPreview(true));
        StopPreviewCommand = new RelayCommand(() => SetPreview(false));
        PlayPauseCommand = new RelayCommand(() => IsPlaying = !IsPlaying);
        NextCommand = new RelayCommand(() => SeekToLine(CurrentIndex + 1));
        PreviousCommand = new RelayCommand(() => SeekToLine(CurrentIndex - 1));
    }

    public RelayCommand StartPreviewCommand { get; }

    public RelayCommand StopPreviewCommand { get; }

    public RelayCommand PlayPauseCommand { get; }

    public RelayCommand NextCommand { get; }

    public RelayCommand PreviousCommand { get; }

    public bool IsPreview
    {
        get => _isPreview;
        private set => Set(ref _isPreview, value);
    }

    public bool IsPlaying
    {
        get => _isPlaying;
        set => Set(ref _isPlaying, value && IsPreview);
    }

    public string Title => "Lagu Contoh";

    public string Artist => "Data pratinjau, bukan pemutar asli";

    public double DurationSeconds => SampleDuration.TotalSeconds;

    public double PositionSeconds
    {
        get => _position.TotalSeconds;
        set => MoveTo(TimeSpan.FromSeconds(Math.Clamp(value, 0, DurationSeconds)));
    }

    public string PositionText => Format(_position);

    public string DurationText => Format(SampleDuration);

    public int CurrentIndex => LyricsTimeline.IndexAt(SampleLines, _position);

    public string PreviousLine => LineAt(CurrentIndex - 1);

    public string CurrentLine => LineAt(CurrentIndex);

    public string NextLine => LineAt(CurrentIndex + 1);

    public void Advance(TimeSpan elapsed)
    {
        if (IsPlaying)
        {
            MoveTo(TimeSpan.FromTicks((_position + elapsed).Ticks % SampleDuration.Ticks));
        }
    }

    private static string LineAt(int index) =>
        index >= 0 && index < SampleLines.Length ? SampleLines[index].Text : "";

    private static string Format(TimeSpan time) => time.ToString(@"mm\:ss", CultureInfo.InvariantCulture);

    private void SetPreview(bool on)
    {
        IsPreview = on;
        MoveTo(TimeSpan.Zero);
        IsPlaying = on;
    }

    private void SeekToLine(int index) =>
        MoveTo(SampleLines[Math.Clamp(index, 0, SampleLines.Length - 1)].Start);

    private void MoveTo(TimeSpan position)
    {
        var line = CurrentIndex;
        _position = position;
        Raise(nameof(PositionSeconds));
        Raise(nameof(PositionText));
        if (CurrentIndex != line)
        {
            Raise(nameof(CurrentIndex));
            Raise(nameof(PreviousLine));
            Raise(nameof(CurrentLine));
            Raise(nameof(NextLine));
        }
    }
}
