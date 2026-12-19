using System.Globalization;
using NovaIsland.Core.Music;
using NovaIsland.Core.Mvvm;
using NovaIsland.Core.Prayer;
using NovaIsland.Core.Settings;
using NovaIsland.Core.Status;

namespace NovaIsland.Core.Island;

public sealed record IslandNotice(string Title, string Message, bool IsNetwork);

public sealed class IslandViewModel : ObservableObject
{
    private static readonly CultureInfo DateCulture = CultureInfo.GetCultureInfo("id-ID");

    private bool _applyingProfile;
    private IslandState _state;
    private IslandNotice? _notice;
    private string _time = "";
    private string _date = "";
    private string _longDate = "";
    private string _greeting = "";
    private CompactActivity _announcedActivity;
    private double _announcedStrip = LyricsLayout.StripHeight(LyricsLines.CurrentAndNext, 14);

    public IslandViewModel(AppSettings? settings = null)
    {
        Settings = settings ?? new();
        OpenCommand = new RelayCommand(() => State = IslandState.Home);
        CollapseCommand = new RelayCommand(() => State = IslandState.Compact);
        ShowMusicCommand = new RelayCommand(() => State = IslandState.Music);
        ShowLyricsCommand = new RelayCommand(() => State = IslandState.Lyrics);
        ShowPrayerCommand = new RelayCommand(() => State = IslandState.Prayer);
        ShowSystemCommand = new RelayCommand(() => State = IslandState.System);
        ShowPerformanceCommand = new RelayCommand(() => State = IslandState.Performance);
        ShowSettingsCommand = new RelayCommand(() => State = IslandState.Settings);
        HideLyricsCommand = new RelayCommand(() => Settings.ShowLyrics = false);
        BackCommand = new RelayCommand(
            () => State = State == IslandState.Lyrics ? IslandState.Music
                : State == IslandState.Performance ? IslandState.System : IslandState.Home);
        Music.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MusicViewModel.HasMedia) or nameof(MusicViewModel.IsPlaying)
                or nameof(MusicViewModel.HasLyrics))
            {
                RaiseActivity();
            }
            else if (e.PropertyName is nameof(MusicViewModel.CurrentLine) or nameof(MusicViewModel.LyricsStatus)
                or nameof(MusicViewModel.Title) or nameof(MusicViewModel.Artist) or nameof(MusicViewModel.IsLive))
            {
                Raise(nameof(Minimal));
            }
        };
        Settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppSettings.GlassProfile) && !_applyingProfile)
            {
                // Picking a material sets the sliders; the label alone never overwrites sliders when settings load.
                _applyingProfile = true;
                Settings.ApplyGlassProfile(Settings.GlassProfile);
                _applyingProfile = false;
            }

            if (e.PropertyName is nameof(AppSettings.ShowLyrics) or nameof(AppSettings.LyricsLines)
                or nameof(AppSettings.LyricsFontSize) or nameof(AppSettings.LyricsPlacement)
                or nameof(AppSettings.ShowArtwork) or nameof(AppSettings.ShowTitle) or nameof(AppSettings.ShowArtist)
                or nameof(AppSettings.ShowClock) or nameof(AppSettings.ShowVisualizer) or nameof(AppSettings.IdleStyle)
                or nameof(AppSettings.ClosedWidth) or nameof(AppSettings.ClosedHeight) or nameof(AppSettings.CompactScale)
                or nameof(AppSettings.ExpandedHeight) or nameof(AppSettings.CornerCurve)
                or nameof(AppSettings.MinimalLyricsIdle) or nameof(AppSettings.LyricsNotFound))
            {
                RaiseActivity();
                Raise(nameof(LyricsStripHeight));
                Raise(nameof(Metrics));
            }
        };
        Prayer.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PrayerViewModel.IsPreview))
            {
                Raise(nameof(Activity));
            }
        };
    }

    public AppSettings Settings { get; }

    public StatusViewModel Status { get; } = new();

    /// <summary>Live PC readings; active (and sampled) only while the Performance page is open.</summary>
    public NovaIsland.Core.Performance.PerformanceViewModel Performance { get; } = new();

    public MusicViewModel Music { get; } = new();

    public PrayerViewModel Prayer { get; } = new();

    public RelayCommand OpenCommand { get; }

    public RelayCommand CollapseCommand { get; }

    public RelayCommand ShowMusicCommand { get; }

    public RelayCommand ShowLyricsCommand { get; }

    public RelayCommand ShowPrayerCommand { get; }

    public RelayCommand ShowSystemCommand { get; }

    public RelayCommand ShowPerformanceCommand { get; }

    public RelayCommand ShowSettingsCommand { get; }

    public RelayCommand BackCommand { get; }

    /// <summary>Turns the automatic lyrics off; they can be turned on again in the settings.</summary>
    public RelayCommand HideLyricsCommand { get; }

    /// <summary>Media takes the pill over a prayer reminder.</summary>
    public CompactActivity Activity => Settings.MinimalLyricsIdle && Music.HasMedia ? CompactActivity.MusicMinimal
        : ShowsLyricsStrip ? CompactActivity.MusicLyrics
        : Music.HasMedia ? CompactActivity.Music
        : Prayer.IsPreview ? CompactActivity.Prayer : CompactActivity.Idle;

    /// <summary>
    /// Lyrics grow out of the pill by themselves, only for a real song that is playing, with synchronised lyrics,
    /// when the user has not turned them off. Pausing or stopping folds them away again.
    /// </summary>
    public bool ShowsLyricsStrip => LyricsReady && Settings.LyricsPlacement == LyricsPlacement.Below && !Settings.MinimalLyricsIdle;

    /// <summary>Lyrics take the place of the title inside the closed pill.</summary>
    public bool LyricsInside => LyricsReady && Settings.LyricsPlacement == LyricsPlacement.Inside && !Settings.MinimalLyricsIdle;

    /// <summary>The current line is shown on the expanded music page and Home, wherever the closed pill shows lyrics.</summary>
    public bool PanelLyrics => Settings.ShowLyrics && Music.IsLive && Music.HasLyrics;

    private bool LyricsReady => Settings.ShowLyrics && Music.IsLive && Music.IsPlaying && Music.HasLyrics;

    public IslandMetrics Metrics => new(Settings.ClosedWidth, Settings.ClosedHeight, Settings.ExpandedHeight, Settings.CornerCurve);

    /// <summary>What the closed music pill shows, given its width and the user's choices.</summary>
    public ClosedContent Closed => ClosedLayout.Music(
        IslandGeometry.For(IslandState.Compact, CompactActivity.Music, Settings.CompactScale, Settings.ExpandedWidth, 0, Metrics).Width,
        Settings);

    public bool IdleClock => ClosedLayout.IdleClock(Settings.ClosedWidth, Settings);

    /// <summary>What the minimal lyrics pill shows right now.</summary>
    public MinimalDisplay Minimal => MinimalLyrics.Compute(Music, Settings);

    /// <summary>The slim lyrics-only pill is showing.</summary>
    public bool IsMinimalPill => Activity == CompactActivity.MusicMinimal;

    /// <summary>Font size of the minimal line: the lyric size, kept inside the slim pill.</summary>
    public double MinimalFontSize => Math.Min(Settings.LyricsFontSize, Math.Max(11, Settings.ClosedHeight * 0.5));

    /// <summary>The music pill is showing, with or without lyrics under it.</summary>
    public bool IsMusicPill => Activity is CompactActivity.Music or CompactActivity.MusicLyrics;

    /// <summary>Height of the pill's own row (without the lyrics strip), so its content stays put when the strip grows.</summary>
    public double PillRowHeight => IslandGeometry.For(
        IslandState.Compact, IsMusicPill ? CompactActivity.Music : Activity, Settings.CompactScale, Settings.ExpandedWidth, 0, Metrics).Height;

    public double LyricsStripHeight => LyricsLayout.StripHeight(Settings.LyricsLines, Settings.LyricsFontSize);

    public IslandShape Shape => IslandGeometry.For(
        State, Activity, Settings.CompactScale, Settings.ExpandedWidth, LyricsStripHeight, Metrics);

    /// <summary>Announces a change only when the pill would really look different.</summary>
    private void RaiseActivity()
    {
        Raise(nameof(Closed));
        Raise(nameof(LyricsInside));
        Raise(nameof(PanelLyrics));
        Raise(nameof(IdleClock));
        Raise(nameof(PillRowHeight));
        Raise(nameof(Minimal));
        Raise(nameof(IsMinimalPill));
        Raise(nameof(MinimalFontSize));
        var activity = Activity;
        var height = LyricsStripHeight;
        if (activity == _announcedActivity && height == _announcedStrip)
        {
            return;
        }

        _announcedActivity = activity;
        _announcedStrip = height;
        Raise(nameof(Activity));
        Raise(nameof(ShowsLyricsStrip));
        Raise(nameof(IsMusicPill));
    }

    /// <summary>Raises PropertyChanged only on a real change, so repeated requests never restart an animation.</summary>
    public IslandState State
    {
        get => _state;
        private set
        {
            var wasExpanded = IsExpanded;
            if (Set(ref _state, value))
            {
                Performance.Active = value == IslandState.Performance;
                if (wasExpanded != IsExpanded)
                {
                    Raise(nameof(IsExpanded));
                }
            }
        }
    }

    /// <summary>True for the panels the user opened; a notification does not count.</summary>
    public bool IsExpanded => State is not (IslandState.Compact or IslandState.Notification);

    public IslandNotice? Notice
    {
        get => _notice;
        private set => Set(ref _notice, value);
    }

    public string Time
    {
        get => _time;
        private set => Set(ref _time, value);
    }

    public string Date
    {
        get => _date;
        private set => Set(ref _date, value);
    }

    public string LongDate
    {
        get => _longDate;
        private set => Set(ref _longDate, value);
    }

    public string Greeting
    {
        get => _greeting;
        private set => Set(ref _greeting, value);
    }

    public void UpdateClock(DateTime now)
    {
        Time = now.ToString("HH:mm", CultureInfo.InvariantCulture);
        Date = now.ToString("ddd, d MMM", DateCulture);
        LongDate = now.ToString("ddd, d MMM yyyy", DateCulture);
        Greeting = now.Hour switch
        {
            >= 4 and < 11 => "Selamat pagi",
            >= 11 and < 15 => "Selamat siang",
            >= 15 and < 18 => "Selamat sore",
            _ => "Selamat malam",
        };
    }

    /// <summary>Records a power reading and announces only a real plug or unplug.</summary>
    public void ApplyPower(int? percent, bool? pluggedIn)
    {
        var before = Status.PluggedIn;
        Status.UpdatePower(percent, pluggedIn);
        if (before is not null && pluggedIn is not null && before != pluggedIn)
        {
            var level = percent is null ? "" : $"Baterai {percent}%";
            Notify(new(pluggedIn.Value ? "Pengisi daya terhubung" : "Memakai baterai", level, false));
        }
    }

    public void ApplyNetwork(bool online)
    {
        var before = Status.IsOnline;
        Status.UpdateNetwork(online);
        if (before != online)
        {
            Notify(online
                ? new("Jaringan tersambung", "Koneksi tersedia kembali", true)
                : new("Jaringan terputus", "Perangkat sedang offline", true));
        }
    }

    /// <summary>Notices never interrupt an open panel.</summary>
    public void Notify(IslandNotice notice)
    {
        if (Settings.Notifications && !IsExpanded)
        {
            Notice = notice;
            State = IslandState.Notification;
        }
    }

    public void DismissNotice()
    {
        if (State == IslandState.Notification)
        {
            State = IslandState.Compact;
        }
    }

    /// <summary>Delay until the clock text next changes, so the timer wakes once a minute.</summary>
    public static TimeSpan UntilNextMinute(DateTime now) =>
        TimeSpan.FromTicks(TimeSpan.TicksPerMinute - (now.Ticks % TimeSpan.TicksPerMinute));
}
