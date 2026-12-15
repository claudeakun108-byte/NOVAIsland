using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NovaIsland.App.Native;
using NovaIsland.Core.Logging;
using NovaIsland.Core.Rendering;

namespace NovaIsland.App.Services;

/// <summary>
/// Real frosted glass: copies the screen behind the window, blurs a tiny version and hands it to the view.
/// This needs the window to be left out of screen captures, otherwise it would capture itself. The pixels stay
/// in memory and are never saved or sent anywhere.
/// </summary>
public sealed class LiveBackdrop : IDisposable
{
    private static readonly TimeSpan OpenInterval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan IdleInterval = TimeSpan.FromSeconds(2);

    private readonly IntPtr _window;
    private readonly Action<ImageSource?> _show;
    private readonly FileLogger _log;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = IdleInterval };
    private WriteableBitmap? _bitmap;
    private int[] _pixels = [];
    private int _hash;
    private double _strength = 0.6;
    private bool _enabled;
    private bool _paused;

    public LiveBackdrop(IntPtr window, Action<ImageSource?> show, FileLogger log)
    {
        _window = window;
        _show = show;
        _log = log;
        _timer.Tick += (_, _) => Capture();
    }

    /// <summary>Blur intensity, 0-1.</summary>
    public double Strength
    {
        get => _strength;
        set
        {
            if (Math.Abs(value - _strength) > 0.001)
            {
                _strength = value;
                _hash = 0; // draw again even though the screen is unchanged
            }
        }
    }

    public void SetEnabled(bool enabled)
    {
        if (enabled == _enabled)
        {
            return;
        }

        if (enabled && !NativeMethods.SetWindowDisplayAffinity(_window, NativeMethods.WdaExcludeFromCapture))
        {
            _log.Info("Live blur is not supported here; using the translucent glass");
            return;
        }

        _enabled = enabled;
        if (enabled)
        {
            _log.Info("Live blur on");
            _timer.Start();
            // Give the compositor a moment to apply the capture exclusion before the first copy.
            _timer.Dispatcher.BeginInvoke(Capture, DispatcherPriority.ApplicationIdle);
        }
        else
        {
            _timer.Stop();
            NativeMethods.SetWindowDisplayAffinity(_window, 0);
            _bitmap = null;
            _hash = 0;
            _show(null);
            _log.Info("Live blur off");
        }
    }

    public void SetExpanded(bool expanded)
    {
        _timer.Interval = expanded ? OpenInterval : IdleInterval;
        if (expanded && _enabled)
        {
            Capture();
        }
    }

    public void SetPaused(bool paused)
    {
        _paused = paused;
        if (_enabled)
        {
            _timer.IsEnabled = !paused;
        }
    }

    public void Dispose() => _timer.Stop();

    private void Capture()
    {
        if (!_enabled || _paused || !NativeMethods.GetWindowRect(_window, out var rect))
        {
            return;
        }

        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0 || !CopyScreen(rect.Left, rect.Top, width, height))
        {
            return;
        }

        var hash = new HashCode();
        hash.AddBytes(MemoryMarshal.AsBytes(_pixels.AsSpan(0, width * height)));
        var value = hash.ToHashCode();
        if (value == _hash && _bitmap is not null)
        {
            return;
        }

        _hash = value;
        var small = BackdropBlur.Process(_pixels.AsSpan(0, width * height), width, height, _strength);
        var (w, h) = BackdropBlur.OutputSize(width, height);
        var created = _bitmap is null || _bitmap.PixelWidth != w || _bitmap.PixelHeight != h;
        if (created)
        {
            _bitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
        }

        _bitmap!.WritePixels(new Int32Rect(0, 0, w, h), small, w * 4, 0);
        if (created)
        {
            _show(_bitmap);
        }
    }

    private bool CopyScreen(int x, int y, int width, int height)
    {
        var screen = NativeMethods.GetDC(IntPtr.Zero);
        var memory = NativeMethods.CreateCompatibleDC(screen);
        var header = new NativeMethods.BitmapInfoHeader
        {
            Size = Marshal.SizeOf<NativeMethods.BitmapInfoHeader>(),
            Width = width,
            Height = -height, // top-down rows
            Planes = 1,
            BitCount = 32,
        };
        var section = NativeMethods.CreateDIBSection(memory, ref header, 0, out var bits, IntPtr.Zero, 0);
        var copied = false;
        if (section != IntPtr.Zero)
        {
            var old = NativeMethods.SelectObject(memory, section);
            if (NativeMethods.BitBlt(memory, 0, 0, width, height, screen, x, y, NativeMethods.SrcCopy))
            {
                NativeMethods.GdiFlush();
                if (_pixels.Length < width * height)
                {
                    _pixels = new int[width * height];
                }

                Marshal.Copy(bits, _pixels, 0, width * height);
                copied = true;
            }

            NativeMethods.SelectObject(memory, old);
            NativeMethods.DeleteObject(section);
        }

        NativeMethods.DeleteDC(memory);
        NativeMethods.ReleaseDC(IntPtr.Zero, screen);
        return copied;
    }
}
