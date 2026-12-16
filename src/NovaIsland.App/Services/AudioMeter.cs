using System.Runtime.InteropServices;

namespace NovaIsland.App.Services;

/// <summary>
/// Reads the real peak level of the default audio output (the same meter the Windows volume mixer draws).
/// It measures everything that plays on that device, not one app. Nothing is recorded; there is no audio capture.
/// </summary>
public sealed class AudioMeter : IDisposable
{
    private IAudioMeterInformation? _meter;
    private bool _failed;

    /// <summary>Peak level 0-1, or -1 when no audio device can be read.</summary>
    public float Peak()
    {
        if (_failed)
        {
            return -1;
        }

        try
        {
            _meter ??= Open();
            if (_meter is null)
            {
                _failed = true;
                return -1;
            }

            _meter.GetPeakValue(out var peak);
            return Math.Clamp(peak, 0, 1);
        }
        catch (Exception e) when (e is COMException or InvalidCastException or InvalidOperationException)
        {
            Release(); // the default device may have changed; try again on the next reading
            return 0;
        }
    }

    public void Dispose() => Release();

    private void Release()
    {
        if (_meter is not null)
        {
            Marshal.ReleaseComObject(_meter);
            _meter = null;
        }
    }

    private static IAudioMeterInformation? Open()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        try
        {
            if (enumerator.GetDefaultAudioEndpoint(0 /* render */, 1 /* multimedia */, out var device) != 0 || device is null)
            {
                return null;
            }

            try
            {
                var iid = typeof(IAudioMeterInformation).GUID;
                return device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out var meter) == 0 ? (IAudioMeterInformation)meter : null;
            }
            finally
            {
                Marshal.ReleaseComObject(device);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private sealed class MMDeviceEnumeratorComObject;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);

        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice? device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object interfacePointer);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);
    }
}
