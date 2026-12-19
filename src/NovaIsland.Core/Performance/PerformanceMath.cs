using System.Globalization;

namespace NovaIsland.Core.Performance;

/// <summary>Pure helpers: unit tested, no Windows calls.</summary>
public static class PerformanceMath
{
    /// <summary>Clamps to 0..100; NaN, infinity and negatives from a broken counter become null.</summary>
    public static double? Percent(double? value)
    {
        if (value is not { } v || double.IsNaN(v) || double.IsInfinity(v) || v < 0)
        {
            return null;
        }

        return Math.Min(100, v);
    }

    /// <summary>Used share of physical memory, or null if the totals are not usable.</summary>
    public static double? MemoryPercent(long total, long available)
    {
        if (total <= 0 || available < 0 || available > total)
        {
            return null;
        }

        return (total - available) * 100.0 / total;
    }

    /// <summary>Bytes per second from two readings of a cumulative counter. A reset (new value lower) or a zero interval yields null.</summary>
    public static double? Rate(long previous, long current, double seconds)
    {
        if (seconds <= 0 || current < previous)
        {
            return null;
        }

        return (current - previous) / seconds;
    }

    /// <summary>CPU share of one process over an interval, normalised by logical processors.</summary>
    public static double? ProcessCpu(TimeSpan previous, TimeSpan current, double seconds, int logicalProcessors)
    {
        if (seconds <= 0 || logicalProcessors <= 0 || current < previous)
        {
            return null;
        }

        return Percent((current - previous).TotalSeconds / (seconds * logicalProcessors) * 100);
    }

    /// <summary>CPU share from two GetSystemTimes readings (kernel time includes idle).</summary>
    public static double? CpuFromTimes(long idle0, long kernel0, long user0, long idle1, long kernel1, long user1)
    {
        var total = kernel1 - kernel0 + (user1 - user0);
        var idle = idle1 - idle0;
        if (total <= 0 || idle < 0 || idle > total)
        {
            return null;
        }

        return Percent((total - idle) * 100.0 / total);
    }

    public static string FormatBytes(long? bytes)
    {
        if (bytes is not { } b || b < 0)
        {
            return "N/A";
        }

        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = b;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{value:0} {units[unit]}")
            : string.Create(CultureInfo.InvariantCulture, $"{value:0.#} {units[unit]}");
    }

    public static string FormatRate(double? bytesPerSecond) =>
        bytesPerSecond is { } r && r >= 0 && !double.IsNaN(r) && !double.IsInfinity(r)
            ? FormatBytes((long)r) + "/s"
            : "N/A";

    public static string FormatPercent(double? percent) =>
        Percent(percent) is { } p ? string.Create(CultureInfo.InvariantCulture, $"{p:0}%") : "N/A";

    /// <summary>
    /// Reads the LUID out of a GPU Engine instance such as
    /// <c>pid_1234_luid_0x00000000_0x0000ABCD_phys_0_eng_3_engtype_3D</c> → "0x00000000_0x0000ABCD".
    /// </summary>
    public static bool TryParseEngineInstance(string instance, out string luid, out string engineType)
    {
        luid = "";
        engineType = "";
        var l = instance.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
        var p = instance.IndexOf("_phys_", StringComparison.OrdinalIgnoreCase);
        var t = instance.IndexOf("engtype_", StringComparison.OrdinalIgnoreCase);
        if (l < 0 || p <= l || t < 0)
        {
            return false;
        }

        luid = instance.Substring(l + 5, p - l - 5).ToLowerInvariant();
        engineType = instance[(t + 8)..];
        return luid.Length > 0 && engineType.Length > 0;
    }

    /// <summary>
    /// Adapter utilisation = the busiest engine type, each engine type being the sum of its engines across processes
    /// (the same way Task Manager reports it). Instances that cannot be parsed are ignored.
    /// </summary>
    public static IReadOnlyDictionary<string, double> GpuUtilisationByLuid(IEnumerable<(string Instance, double Value)> engines)
    {
        var sums = new Dictionary<(string Luid, string Type), double>();
        foreach (var (instance, value) in engines)
        {
            if (!TryParseEngineInstance(instance, out var luid, out var type) || Percent(value) is not { } v)
            {
                continue;
            }

            sums[(luid, type)] = sums.GetValueOrDefault((luid, type)) + v;
        }

        var result = new Dictionary<string, double>();
        foreach (var ((luid, _), sum) in sums)
        {
            result[luid] = Math.Max(result.GetValueOrDefault(luid), Math.Min(100, sum));
        }

        return result;
    }

    /// <summary>LUID of a GPU Adapter Memory instance such as <c>luid_0x00000000_0x0000ABCD_phys_0</c>.</summary>
    public static bool TryParseAdapterInstance(string instance, out string luid)
    {
        luid = "";
        var l = instance.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
        var p = instance.IndexOf("_phys_", StringComparison.OrdinalIgnoreCase);
        if (l < 0 || p <= l)
        {
            return false;
        }

        luid = instance.Substring(l + 5, p - l - 5).ToLowerInvariant();
        return luid.Length > 0;
    }

    /// <summary>Sums a counter per adapter (used for dedicated and shared memory in use).</summary>
    public static IReadOnlyDictionary<string, long> SumByAdapter(IEnumerable<(string Instance, double Value)> values)
    {
        var result = new Dictionary<string, long>();
        foreach (var (instance, value) in values)
        {
            if (!TryParseAdapterInstance(instance, out var luid) || double.IsNaN(value) || double.IsInfinity(value) || value < 0)
            {
                continue;
            }

            result[luid] = result.GetValueOrDefault(luid) + (long)value;
        }

        return result;
    }

    /// <summary>Hardware adapters only; the software renderer Windows always lists is kept only when nothing else exists.</summary>
    public static IReadOnlyList<GpuSample> PreferHardware(IReadOnlyList<GpuSample> adapters)
    {
        var hardware = adapters.Where(a => !a.IsSoftware).ToList();
        return hardware.Count > 0 ? hardware : adapters;
    }

    /// <summary>Normalises a DXGI LUID (high, low) to the form used in counter instance names.</summary>
    public static string LuidKey(int high, uint low) =>
        string.Create(CultureInfo.InvariantCulture, $"0x{(uint)high:x8}_0x{low:x8}");
}

/// <summary>Fixed-length history for the graphs; oldest value drops out first.</summary>
public sealed class History(int length = 60)
{
    private readonly Queue<double> _values = new();

    public int Length { get; } = length;

    /// <summary>Adds a reading; null (unavailable) is stored as 0 so the graph keeps its time axis.</summary>
    public IReadOnlyList<double> Add(double? value)
    {
        _values.Enqueue(value ?? 0);
        while (_values.Count > Length)
        {
            _values.Dequeue();
        }

        return _values.ToArray();
    }

    public void Clear() => _values.Clear();
}
