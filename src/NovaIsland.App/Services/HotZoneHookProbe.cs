using System.Diagnostics;
using System.Runtime.InteropServices;
using NovaIsland.App.Native;

namespace NovaIsland.App.Services;

/// <summary>
/// Stage 2B experiment (NOVA_HOTZONE_PROBE=1 only): detects the pointer over the hot zone with a low-level mouse hook.
/// The hook only observes. It always passes the event on, so clicks and moves keep reaching the app behind. It does not
/// touch AutoHideMachine and nothing in the normal app creates it.
/// </summary>
public sealed class HotZoneHookProbe(Action<string> log) : IDisposable
{
    private const int LogLimit = 200;

    // Held in a field so the delegate is not collected while Windows still calls it.
    private NativeMethods.HookProc? _callback;
    private IntPtr _hook;
    private int _left, _top, _width, _height;
    private bool _inside;
    private long _moves, _insideMoves, _enters, _leaves, _ticks, _maxTicks;
    private int _logged;

    public bool IsRunning => _hook != IntPtr.Zero;

    /// <summary>Screen rectangle in physical pixels (the app is per-monitor DPI aware, so the hook reports physical pixels).</summary>
    public void SetZone(int left, int top, int width, int height) => (_left, _top, _width, _height) = (left, top, width, height);

    public bool Start()
    {
        if (_hook != IntPtr.Zero)
        {
            return true;
        }

        _callback = OnHook;
        _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WhMouseLl, _callback, NativeMethods.GetModuleHandle(null), 0);
        log($"HOTZONE hook installed={_hook != IntPtr.Zero}");
        return _hook != IntPtr.Zero;
    }

    public void Stop()
    {
        if (_hook == IntPtr.Zero)
        {
            return;
        }

        var released = NativeMethods.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        _callback = null;
        var average = _moves == 0 ? 0 : _ticks * 1_000_000.0 / Stopwatch.Frequency / _moves;
        var max = _maxTicks * 1_000_000.0 / Stopwatch.Frequency;
        log($"HOTZONE hook summary moves={_moves} insideMoves={_insideMoves} enters={_enters} leaves={_leaves} avgCallbackUs={average:0.0} maxCallbackUs={max:0.0}");
        log($"HOTZONE hook released={released}");
    }

    /// <summary>Installs and removes the hook repeatedly and reports whether USER objects or handles grew.</summary>
    public void SelfCheck(int cycles = 100)
    {
        var process = Process.GetCurrentProcess();
        var userBefore = NativeMethods.GetGuiResources(process.Handle, 1);
        process.Refresh();
        var handlesBefore = process.HandleCount;
        var failures = 0;
        for (var i = 0; i < cycles; i++)
        {
            var probe = new HotZoneHookProbe(_ => { });
            if (!probe.Start())
            {
                failures++;
            }

            probe.Stop();
        }

        process.Refresh();
        var userAfter = NativeMethods.GetGuiResources(process.Handle, 1);
        log($"HOTZONE selfcheck cycles={cycles} failures={failures} userObjects {userBefore}->{userAfter} handles {handlesBefore}->{process.HandleCount}");
    }

    public void Dispose() => Stop();

    private IntPtr OnHook(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && (int)wParam == NativeMethods.WmMouseMove)
        {
            var started = Stopwatch.GetTimestamp();
            var data = Marshal.PtrToStructure<NativeMethods.MouseHookData>(lParam);
            var inside = data.Position.X >= _left && data.Position.X < _left + _width
                && data.Position.Y >= _top && data.Position.Y < _top + _height;
            _moves++;
            if (inside)
            {
                _insideMoves++;
            }

            if (inside != _inside)
            {
                _inside = inside;
                if (inside)
                {
                    _enters++;
                }
                else
                {
                    _leaves++;
                }

                if (_logged++ < LogLimit)
                {
                    log($"HOTZONE {(inside ? "ENTER" : "LEAVE")} #{(inside ? _enters : _leaves)} at {data.Position.X},{data.Position.Y}");
                }
            }

            var elapsed = Stopwatch.GetTimestamp() - started;
            _ticks += elapsed;
            _maxTicks = Math.Max(_maxTicks, elapsed);
        }

        // Never swallowed.
        return NativeMethods.CallNextHookEx(_hook, code, wParam, lParam);
    }
}
