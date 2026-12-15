using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using NovaIsland.App.Native;
using NovaIsland.Core.Theming;

namespace NovaIsland.App.Theming;

/// <summary>A small copy of a background picture, with its main colour and brightness.</summary>
public sealed record WallpaperImage(string Key, int[] Pixels, int Width, int Height, Rgb? Dominant, double Luminance)
{
    public BackdropInfo Info => new(Dominant, Luminance);
}

/// <summary>Reads the wallpaper file Windows is using. The screen itself is never captured here.</summary>
public static class Wallpaper
{
    private const int DecodeWidth = 480;

    /// <returns>Null when the wallpaper is unchanged since <paramref name="knownKey"/> or cannot be read.</returns>
    public static WallpaperImage? LoadIfChanged(string? knownKey)
    {
        var path = CurrentPath();
        if (path is not null)
        {
            var file = new FileInfo(path);
            var key = string.Create(CultureInfo.InvariantCulture, $"{path}|{file.LastWriteTimeUtc.Ticks}|{file.Length}");
            return key == knownKey ? null : Decode(path, key);
        }

        // A plain colour background has no file.
        var colour = BackgroundColour();
        var solidKey = "solid|" + colour.Hex;
        if (solidKey == knownKey)
        {
            return null;
        }

        return Solid(solidKey, colour);
    }

    /// <summary>A flat colour as a picture, lighter at the top so the glass still has some depth.</summary>
    public static WallpaperImage Solid(string key, Rgb colour)
    {
        var top = unchecked((int)0xFF000000) | (Lift(colour.R) << 16) | (Lift(colour.G) << 8) | Lift(colour.B);
        var bottom = unchecked((int)0xFF000000) | (colour.R << 16) | (colour.G << 8) | colour.B;
        int[] pixels = [top, top, bottom, bottom];
        return new WallpaperImage(key, pixels, 2, 2, colour, colour.Luminance);

        static int Lift(int channel) => channel + ((255 - channel) / 10);
    }

    /// <summary>Decodes a picture file small. Returns null when it cannot be read.</summary>
    public static WallpaperImage? LoadFile(string path, string key) => Decode(path, key);

    public static BitmapSource ToBitmap(WallpaperImage image)
    {
        var bitmap = BitmapSource.Create(
            image.Width, image.Height, 96, 96, PixelFormats.Bgra32, null, image.Pixels, image.Width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    public static (int[] Pixels, int Width, int Height) Pixels(BitmapSource source)
    {
        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        var pixels = new int[converted.PixelWidth * converted.PixelHeight];
        converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);
        return (pixels, converted.PixelWidth, converted.PixelHeight);
    }

    private static string? CurrentPath()
    {
        var buffer = new StringBuilder(520);
        return NativeMethods.SystemParametersInfo(NativeMethods.SpiGetDeskWallpaper, buffer.Capacity, buffer, 0)
               && File.Exists(buffer.ToString())
            ? buffer.ToString()
            : null;
    }

    private static Rgb BackgroundColour()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Colors");
        var parts = (key?.GetValue("Background") as string)?.Split(' ');
        return parts is { Length: 3 } && byte.TryParse(parts[0], out var r) && byte.TryParse(parts[1], out var g)
               && byte.TryParse(parts[2], out var b)
            ? new Rgb(r, g, b)
            : new Rgb(0, 0, 0);
    }

    private static WallpaperImage? Decode(string path, string key)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = DecodeWidth;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            var (pixels, width, height) = Pixels(image);
            return new WallpaperImage(key, pixels, width, height, PaletteExtractor.Dominant(pixels), PaletteExtractor.Brightness(pixels));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException
                                      or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }
}
