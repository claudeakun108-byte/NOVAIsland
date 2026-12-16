using NovaIsland.App.Native;
using NovaIsland.Core.Status;

namespace NovaIsland.App.Services;

/// <summary>Whole-system CPU use between two calls.</summary>
public sealed class CpuMeter
{
    private (long Idle, long Kernel, long User)? _last;

    public void Reset() => _last = null;

    public double? Sample()
    {
        if (!NativeMethods.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            return null;
        }

        var last = _last;
        _last = (idle, kernel, user);
        return last is { } l
            ? CpuUsage.Percent((ulong)(idle - l.Idle), (ulong)(kernel - l.Kernel), (ulong)(user - l.User))
            : null;
    }
}
