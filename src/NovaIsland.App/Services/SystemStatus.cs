using System.Net.NetworkInformation;
using Microsoft.Win32;
using NovaIsland.App.Native;

namespace NovaIsland.App.Services;

public static class SystemStatus
{
    public static (int? Percent, bool? PluggedIn) ReadPower()
    {
        if (!NativeMethods.GetSystemPowerStatus(out var status))
        {
            return (null, null);
        }

        // BatteryFlag 128 means no battery; 255 means unknown.
        var hasBattery = status.BatteryFlag != 255 && (status.BatteryFlag & 128) == 0;
        int? percent = hasBattery && status.BatteryLifePercent <= 100 ? status.BatteryLifePercent : null;
        bool? pluggedIn = status.AcLineStatus switch { 0 => false, 1 => true, _ => null };
        return (percent, pluggedIn);
    }

    public static bool NetworkAvailable() => NetworkInterface.GetIsNetworkAvailable();

    /// <summary>The "Transparency effects" switch in Windows Settings.</summary>
    public static bool TransparencyEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("EnableTransparency") is not int value || value != 0;
    }
}
