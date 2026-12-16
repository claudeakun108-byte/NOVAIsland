using NovaIsland.Core.Mvvm;

namespace NovaIsland.Core.Status;

public sealed class StatusViewModel : ObservableObject
{
    private const int HistoryLength = 40;

    private readonly Queue<double> _cpu = new();
    private int? _batteryPercent;
    private bool? _pluggedIn;
    private bool _isOnline = true;
    private string _cpuText = "CPU …";
    private IReadOnlyList<double> _cpuHistory = [];

    public int? BatteryPercent
    {
        get => _batteryPercent;
        private set => Set(ref _batteryPercent, value);
    }

    public bool? PluggedIn
    {
        get => _pluggedIn;
        private set => Set(ref _pluggedIn, value);
    }

    public string BatteryText => BatteryPercent is { } percent ? $"{percent}%" : PluggedIn == true ? "AC" : "–";

    /// <summary>0..1, used to draw the battery level.</summary>
    public double BatteryLevel => (BatteryPercent ?? (PluggedIn == true ? 100 : 0)) / 100.0;

    /// <summary>Worth showing on the idle pill.</summary>
    public bool IsBatteryLow => BatteryPercent is <= 20 && PluggedIn != true;

    public bool IsOnline
    {
        get => _isOnline;
        private set => Set(ref _isOnline, value);
    }

    public string NetworkText => IsOnline ? "Terhubung" : "Offline";

    public string CpuText
    {
        get => _cpuText;
        private set => Set(ref _cpuText, value);
    }

    public IReadOnlyList<double> CpuHistory
    {
        get => _cpuHistory;
        private set => Set(ref _cpuHistory, value);
    }

    public void UpdatePower(int? percent, bool? pluggedIn)
    {
        BatteryPercent = percent;
        PluggedIn = pluggedIn;
        Raise(nameof(BatteryText));
        Raise(nameof(BatteryLevel));
        Raise(nameof(IsBatteryLow));
    }

    public void UpdateNetwork(bool online)
    {
        IsOnline = online;
        Raise(nameof(NetworkText));
    }

    public void AddCpuSample(double percent)
    {
        var value = Math.Clamp(percent, 0, 100);
        _cpu.Enqueue(value);
        while (_cpu.Count > HistoryLength)
        {
            _cpu.Dequeue();
        }

        CpuText = $"CPU {Math.Round(value)}%";
        CpuHistory = [.. _cpu];
    }
}

public static class CpuUsage
{
    /// <summary>Percent busy between two GetSystemTimes readings. Kernel time includes idle time.</summary>
    public static double Percent(ulong idleDelta, ulong kernelDelta, ulong userDelta)
    {
        var total = kernelDelta + userDelta;
        return total == 0 || idleDelta > total ? 0 : 100.0 * (total - idleDelta) / total;
    }
}
