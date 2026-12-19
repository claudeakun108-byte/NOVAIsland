namespace NovaIsland.Core.Performance;

/// <summary>One GPU as reported by DXGI plus whatever the performance counters could add. Null means "not available", never a guess.</summary>
public sealed record GpuSample(
    string Name,
    long DedicatedBytes,
    long SharedBytes,
    bool IsSoftware,
    string Luid,
    double? Utilization,
    long? DedicatedUsedBytes,
    long? SharedUsedBytes)
{
    /// <summary>Windows exposes no vendor-neutral temperature API, so this is always unavailable unless a real source is added.</summary>
    public double? Temperature => null;

    public string UtilizationText => PerformanceMath.FormatPercent(Utilization);
    public string MemoryText => $"Dedikasi {PerformanceMath.FormatBytes(DedicatedBytes)} · Bersama {PerformanceMath.FormatBytes(SharedBytes)}";
    public string UsedText => $"Terpakai {PerformanceMath.FormatBytes(DedicatedUsedBytes)} / {PerformanceMath.FormatBytes(SharedUsedBytes)}";
}

public sealed record MemorySample(long TotalBytes, long AvailableBytes)
{
    public long UsedBytes => Math.Max(0, TotalBytes - AvailableBytes);
    public double? UsedPercent => PerformanceMath.MemoryPercent(TotalBytes, AvailableBytes);
}

/// <summary>Raw reading of one moment. Every value is optional so a missing counter shows as N/A.</summary>
public sealed record PerformanceSnapshot
{
    public double? CpuTotal { get; init; }
    public double? CpuApp { get; init; }
    public string? ProcessorName { get; init; }
    public int LogicalProcessors { get; init; }
    public MemorySample? Memory { get; init; }
    public long? AppMemoryBytes { get; init; }
    public IReadOnlyList<GpuSample> Gpus { get; init; } = [];
    public double? DiskReadBytesPerSecond { get; init; }
    public double? DiskWriteBytesPerSecond { get; init; }
    public double? NetworkDownBytesPerSecond { get; init; }
    public double? NetworkUpBytesPerSecond { get; init; }
}

/// <summary>Implemented by the Windows layer. Open and Close bracket the time the Performance page is visible.</summary>
public interface IPerformanceSource
{
    void Open();
    PerformanceSnapshot Sample();
    void Close();
}
