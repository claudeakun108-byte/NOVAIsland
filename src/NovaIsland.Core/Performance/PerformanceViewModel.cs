using NovaIsland.Core.Mvvm;

namespace NovaIsland.Core.Performance;

/// <summary>
/// State of the Performance page. It owns no timer: the window samples only while <see cref="Active"/> is true
/// (the page is visible) and hands every reading to <see cref="Apply"/>.
/// </summary>
public sealed class PerformanceViewModel : ObservableObject
{
    private bool _active;
    private bool _hasData;
    private PerformanceSnapshot _snapshot = new();
    private IReadOnlyList<double> _cpuHistory = [];
    private IReadOnlyList<double> _ramHistory = [];
    private IReadOnlyList<double> _gpuHistory = [];
    private readonly History _cpu = new();
    private readonly History _ram = new();
    private readonly History _gpu = new();

    public event Action<bool>? ActiveChanged;

    public bool Active
    {
        get => _active;
        set
        {
            if (!Set(ref _active, value))
            {
                return;
            }

            if (!value)
            {
                // A new visit starts with an empty graph rather than a stale one.
                _cpu.Clear();
                _ram.Clear();
                _gpu.Clear();
                HasData = false;
                _snapshot = new();
                CpuHistory = RamHistory = GpuHistory = [];
                RaiseAll();
            }

            ActiveChanged?.Invoke(value);
        }
    }

    public bool HasData
    {
        get => _hasData;
        private set => Set(ref _hasData, value);
    }

    public PerformanceSnapshot Snapshot => _snapshot;

    public IReadOnlyList<double> CpuHistory { get => _cpuHistory; private set => Set(ref _cpuHistory, value); }
    public IReadOnlyList<double> RamHistory { get => _ramHistory; private set => Set(ref _ramHistory, value); }
    public IReadOnlyList<double> GpuHistory { get => _gpuHistory; private set => Set(ref _gpuHistory, value); }

    public string CpuTotalText => HasData ? PerformanceMath.FormatPercent(_snapshot.CpuTotal) : "…";
    public string CpuAppText => HasData ? PerformanceMath.FormatPercent(_snapshot.CpuApp) : "…";
    public string ProcessorText => string.IsNullOrWhiteSpace(_snapshot.ProcessorName) ? "N/A" : _snapshot.ProcessorName!;
    public string LogicalText => _snapshot.LogicalProcessors > 0 ? $"{_snapshot.LogicalProcessors} prosesor logis" : "N/A";

    public string RamPercentText => HasData ? PerformanceMath.FormatPercent(_snapshot.Memory?.UsedPercent) : "…";
    public string RamTotalText => PerformanceMath.FormatBytes(_snapshot.Memory?.TotalBytes);
    public string RamUsedText => PerformanceMath.FormatBytes(_snapshot.Memory?.UsedBytes);
    public string RamFreeText => PerformanceMath.FormatBytes(_snapshot.Memory?.AvailableBytes);
    public string RamAppText => PerformanceMath.FormatBytes(_snapshot.AppMemoryBytes);

    public IReadOnlyList<GpuSample> Gpus => _snapshot.Gpus;

    /// <summary>Busiest adapter, for the small graph.</summary>
    public double? GpuPeak => _snapshot.Gpus.Where(g => g.Utilization.HasValue).Select(g => g.Utilization).DefaultIfEmpty(null).Max();

    public string GpuCountText => _snapshot.Gpus.Count switch
    {
        0 => HasData ? "Tidak ada adaptor terdeteksi" : "…",
        1 => "1 adaptor",
        var n => $"{n} adaptor",
    };

    public string GpuTemperatureText => "Suhu GPU: N/A (Windows tidak menyediakannya tanpa driver vendor)";

    public string DiskReadText => PerformanceMath.FormatRate(_snapshot.DiskReadBytesPerSecond);
    public string DiskWriteText => PerformanceMath.FormatRate(_snapshot.DiskWriteBytesPerSecond);
    public string NetDownText => PerformanceMath.FormatRate(_snapshot.NetworkDownBytesPerSecond);
    public string NetUpText => PerformanceMath.FormatRate(_snapshot.NetworkUpBytesPerSecond);

    /// <summary>Accepts a reading. Ignored while the page is closed (a late background sample must not revive it).</summary>
    public void Apply(PerformanceSnapshot snapshot)
    {
        if (!_active)
        {
            return;
        }

        _snapshot = snapshot with
        {
            CpuTotal = PerformanceMath.Percent(snapshot.CpuTotal),
            CpuApp = PerformanceMath.Percent(snapshot.CpuApp),
        };
        HasData = true;
        CpuHistory = _cpu.Add(_snapshot.CpuTotal);
        RamHistory = _ram.Add(_snapshot.Memory?.UsedPercent);
        GpuHistory = _gpu.Add(GpuPeak);
        RaiseAll();
    }

    private void RaiseAll()
    {
        foreach (var name in new[]
                 {
                     nameof(Snapshot), nameof(CpuTotalText), nameof(CpuAppText), nameof(ProcessorText), nameof(LogicalText),
                     nameof(RamPercentText), nameof(RamTotalText), nameof(RamUsedText), nameof(RamFreeText), nameof(RamAppText),
                     nameof(Gpus), nameof(GpuPeak), nameof(GpuCountText), nameof(DiskReadText), nameof(DiskWriteText),
                     nameof(NetDownText), nameof(NetUpText),
                 })
        {
            Raise(name);
        }
    }
}
