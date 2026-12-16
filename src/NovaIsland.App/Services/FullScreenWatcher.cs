using System.Runtime.InteropServices;
using NovaIsland.App.Native;

namespace NovaIsland.App.Services;

/// <summary>
/// Asks the shell to report full-screen apps (the same notice the taskbar uses), so no polling is needed.
/// The window registers as an app bar but never reserves any screen space.
/// </summary>
public sealed class FullScreenWatcher : IDisposable
{
    private readonly IntPtr _window;
    private readonly Action<bool> _changed;
    private readonly uint _message;
    private bool _registered;

    public FullScreenWatcher(IntPtr window, Action<bool> changed)
    {
        _window = window;
        _changed = changed;
        _message = NativeMethods.RegisterWindowMessage("NovaIsland.AppBar");
        var data = CreateData();
        _registered = NativeMethods.SHAppBarMessage(NativeMethods.AbmNew, ref data) != UIntPtr.Zero;
    }

    public void HandleMessage(int message, IntPtr wParam, IntPtr lParam)
    {
        if (_registered && message == _message && (int)wParam == NativeMethods.AbnFullScreenApp)
        {
            _changed(lParam != IntPtr.Zero);
        }
    }

    public void Dispose()
    {
        if (_registered)
        {
            var data = CreateData();
            NativeMethods.SHAppBarMessage(NativeMethods.AbmRemove, ref data);
            _registered = false;
        }
    }

    private NativeMethods.AppBarData CreateData() => new()
    {
        Size = Marshal.SizeOf<NativeMethods.AppBarData>(),
        Window = _window,
        CallbackMessage = _message,
    };
}
