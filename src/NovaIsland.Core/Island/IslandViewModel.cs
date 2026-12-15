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

    private IslandState _state;
    private IslandNotice? _notice;
    private string _time = "";
    private string _date = "";
    private string _longDate = "";
    private string _greeting = "";

    public IslandViewModel(AppSettings? settings = null)
    {
        Settings = settings ?? new();
        OpenCommand = new RelayCommand(() => State = IslandState.Home);
        CollapseCommand = new RelayCommand(() => State = IslandState.Compact);
        ShowMusicCommand = new RelayCommand(() => State = IslandState.Music);
        ShowLyricsCommand = new RelayCommand(() => State = IslandState.Lyrics);
        ShowPrayerCommand = new RelayCommand(() => State = IslandState.Prayer);
        ShowSystemCommand = new RelayCommand(() => State = IslandState.System);
        ShowSettingsCommand = new RelayCommand(() => State = IslandState.Settings);
        BackCommand = new RelayCommand(
            () => State = State == IslandState.Lyrics ? IslandState.Music : IslandState.Home);
        Music.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MusicViewModel.IsPreview))
            {
                Raise(nameof(Activity));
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

    public MusicViewModel Music { get; } = new();

    public PrayerViewModel Prayer { get; } = new();

    public RelayCommand OpenCommand { get; }

    public RelayCommand CollapseCommand { get; }

    public RelayCommand ShowMusicCommand { get; }

    public RelayCommand ShowLyricsCommand { get; }

    public RelayCommand ShowPrayerCommand { get; }

    public RelayCommand ShowSystemCommand { get; }

    public RelayCommand ShowSettingsCommand { get; }

    public RelayCommand BackCommand { get; }

    /// <summary>Media takes the pill over a prayer reminder.</summary>
    public CompactActivity Activity => Music.IsPreview ? CompactActivity.Music
        : Prayer.IsPreview ? CompactActivity.Prayer : CompactActivity.Idle;

    public IslandShape Shape => IslandGeometry.For(State, Activity, Settings.CompactScale, Settings.ExpandedWidth);

    /// <summary>Raises PropertyChanged only on a real change, so repeated requests never restart an animation.</summary>
    public IslandState State
    {
        get => _state;
        private set
        {
            var wasExpanded = IsExpanded;
            if (Set(ref _state, value) && wasExpanded != IsExpanded)
            {
                Raise(nameof(IsExpanded));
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
