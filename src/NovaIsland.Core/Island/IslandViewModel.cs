using System.Globalization;
using NovaIsland.Core.Mvvm;

namespace NovaIsland.Core.Island;

/// <summary>A self-contained block shown in the expanded panel. Later stages add their own.</summary>
public interface IIslandModule
{
    string Title { get; }
}

public sealed class StatusModule : ObservableObject, IIslandModule
{
    private string _power = "Tidak diketahui";
    private string _network = "Tidak diketahui";

    public string Title => "STATUS";

    public string Power
    {
        get => _power;
        private set => Set(ref _power, value);
    }

    public string Network
    {
        get => _network;
        private set => Set(ref _network, value);
    }

    /// <param name="batteryPercent">0-100, or null when there is no battery or it is unknown.</param>
    public void UpdatePower(int? batteryPercent, bool? pluggedIn)
    {
        var source = pluggedIn switch
        {
            true => "Adaptor",
            false => "Baterai",
            null => null,
        };

        Power = (batteryPercent, source) switch
        {
            ({ } percent, { } s) => $"{percent}% · {s}",
            ({ } percent, null) => $"{percent}%",
            (null, { } s) => s,
            _ => "Tidak diketahui",
        };
    }

    public void UpdateNetwork(bool available) => Network = available ? "Tersedia" : "Offline";
}

public sealed class IslandViewModel : ObservableObject
{
    private static readonly CultureInfo DateCulture = CultureInfo.GetCultureInfo("id-ID");

    private bool _isExpanded;
    private bool _hasMultipleDisplays;
    private string _time = "";
    private string _date = "";

    public IslandViewModel()
    {
        ExpandCommand = new RelayCommand(() => IsExpanded = true);
        CollapseCommand = new RelayCommand(() => IsExpanded = false);
        Modules = [Status];
    }

    public RelayCommand ExpandCommand { get; }

    public RelayCommand CollapseCommand { get; }

    public StatusModule Status { get; } = new();

    public IReadOnlyList<IIslandModule> Modules { get; }

    /// <summary>Raises PropertyChanged only on a real change, so repeated requests never restart an animation.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        private set => Set(ref _isExpanded, value);
    }

    public bool HasMultipleDisplays
    {
        get => _hasMultipleDisplays;
        set => Set(ref _hasMultipleDisplays, value);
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

    public void UpdateClock(DateTime now)
    {
        Time = now.ToString("HH:mm", CultureInfo.InvariantCulture);
        Date = now.ToString("dddd, d MMMM", DateCulture);
    }

    /// <summary>Delay until the clock text next changes, so the timer wakes once a minute.</summary>
    public static TimeSpan UntilNextMinute(DateTime now) =>
        TimeSpan.FromTicks(TimeSpan.TicksPerMinute - (now.Ticks % TimeSpan.TicksPerMinute));
}
