using System.Runtime.InteropServices;
using NovaIsland.App.Native;
using NovaIsland.Core.Island;

namespace NovaIsland.App.Services;

public sealed record MonitorDetails(IntPtr Handle, string Device, bool IsPrimary, PixelRect Bounds, PixelRect WorkArea, uint Dpi);

public static class Monitors
{
    /// <summary>All monitors, primary first.</summary>
    public static IReadOnlyList<MonitorDetails> All()
    {
        var found = new List<MonitorDetails>();
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, Visit, IntPtr.Zero);
        return [.. found.OrderByDescending(m => m.IsPrimary).ThenBy(m => m.Device, StringComparer.Ordinal)];

        bool Visit(IntPtr monitor, IntPtr hdc, ref NativeMethods.Rect rect, IntPtr data)
        {
            var info = new NativeMethods.MonitorInfoEx { Size = Marshal.SizeOf<NativeMethods.MonitorInfoEx>() };
            if (NativeMethods.GetMonitorInfo(monitor, ref info))
            {
                if (NativeMethods.GetDpiForMonitor(monitor, 0, out var dpi, out _) != 0)
                {
                    dpi = 96;
                }

                var work = info.Work;
                var all = info.Monitor;
                found.Add(new MonitorDetails(
                    monitor,
                    info.Device,
                    (info.Flags & NativeMethods.MonitorInfoPrimary) != 0,
                    new PixelRect(all.Left, all.Top, all.Right - all.Left, all.Bottom - all.Top),
                    new PixelRect(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top),
                    dpi));
            }

            return true;
        }
    }
}
