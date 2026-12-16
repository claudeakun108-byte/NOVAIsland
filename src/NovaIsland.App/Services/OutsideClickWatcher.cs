using System.Runtime.InteropServices;
using NovaIsland.App.Native;

namespace NovaIsland.App.Services;

/// <summary>
/// The island never takes focus, so it cannot rely on Deactivated. A low-level mouse hook is installed only
/// while the panel is open. Every click is passed on unchanged.
/// </summary>
public sealed class OutsideClickWatcher(Action<int, int> onMouseDown) : IDisposable
{
    // Held in a field so the delegate is not collected while Windows still calls it.
    private NativeMethods.HookProc? _callback;
    private IntPtr _hook;

    public bool Start()
    {
        if (_hook != IntPtr.Zero)
        {
            return true;
        }

        _callback = OnHook;
        _hook = NativeMethods.SetWindowsHookEx(
            NativeMethods.WhMouseLl, _callback, NativeMethods.GetModuleHandle(null), 0);
        return _hook != IntPtr.Zero;
    }

    public void Stop()
    {
        if (_hook == IntPtr.Zero)
        {
            return;
        }

        NativeMethods.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        _callback = null;
    }

    public void Dispose() => Stop();

    private IntPtr OnHook(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && (int)wParam is NativeMethods.WmLButtonDown
                or NativeMethods.WmRButtonDown or NativeMethods.WmMButtonDown)
        {
            var data = Marshal.PtrToStructure<NativeMethods.MouseHookData>(lParam);
            onMouseDown(data.Position.X, data.Position.Y);
        }

        return NativeMethods.CallNextHookEx(_hook, code, wParam, lParam);
    }
}
