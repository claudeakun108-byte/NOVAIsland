using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NovaIsland.Core.Theming;

namespace NovaIsland.App.Theming;

/// <summary>Drawn background scenes for the presets. Nothing is loaded from disk; each is drawn once and cached.</summary>
public static class Scenes
{
    public const int Width = 480;
    public const int Height = 270;

    private static readonly Dictionary<string, BitmapSource> Cache = new(StringComparer.OrdinalIgnoreCase);

    private sealed record Look(
        string Sky0, string Sky1, string Sky2, string Sun, double SunX, double SunY, double SunSize,
        string Far, string Near, string Water);

    private static readonly Dictionary<string, Look> Looks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Dark"] = new("#0D0F14", "#171A24", "#262B3B", "#7C8AB8", 0.72, 0.30, 0.55, "#0B0C11", "#12141B", "#0A0B10"),
        ["Light"] = new("#CFE0FF", "#E6E8FA", "#FBEFF2", "#FFF6DC", 0.70, 0.34, 0.9, "#B3C0DE", "#94A5CC", "#A9B9DA"),
        ["Aurora"] = new("#171347", "#4B3A9C", "#C28BD0", "#F0D4FF", 0.30, 0.38, 0.7, "#201650", "#2C2068", "#1B1450"),
        ["Sunset"] = new("#322766", "#D4617F", "#FFB474", "#FFE3A6", 0.62, 0.52, 1.0, "#3A1F4D", "#57284F", "#6B2F55"),
        ["Ocean"] = new("#08264A", "#1F6BB3", "#8ED5F6", "#E8F8FF", 0.76, 0.30, 0.7, "#0C3D6E", "#0A2F58", "#0E4C86"),
        ["Rose"] = new("#4D2A74", "#E37BAE", "#FFD0DA", "#FFF1E6", 0.34, 0.46, 0.8, "#47285F", "#653577", "#7C4488"),
    };

    public static BitmapSource Get(string name)
    {
        var key = Looks.ContainsKey(name) ? name : ThemeBuilder.Presets[2].Name;
        if (!Cache.TryGetValue(key, out var bitmap))
        {
            bitmap = Cache[key] = Draw(Looks[key]);
        }

        return bitmap;
    }

    public static WallpaperImage Image(string name)
    {
        var (pixels, w, h) = Wallpaper.Pixels(Get(name));
        return new WallpaperImage("scene|" + name, pixels, w, h, PaletteExtractor.Dominant(pixels), PaletteExtractor.Brightness(pixels));
    }

    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static BitmapSource Draw(Look look)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var sky = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            sky.GradientStops.Add(new GradientStop(C(look.Sky0), 0));
            sky.GradientStops.Add(new GradientStop(C(look.Sky1), 0.5));
            sky.GradientStops.Add(new GradientStop(C(look.Sky2), 0.78));
            context.DrawRectangle(sky, null, new Rect(0, 0, Width, Height));

            var centre = new Point(Width * look.SunX, Height * look.SunY);
            var halo = new RadialGradientBrush(Color.FromArgb(150, C(look.Sun).R, C(look.Sun).G, C(look.Sun).B), Color.FromArgb(0, 255, 255, 255));
            context.DrawEllipse(halo, null, centre, 150 * look.SunSize, 110 * look.SunSize);
            context.DrawEllipse(new SolidColorBrush(C(look.Sun)) { Opacity = 0.9 }, null, centre, 16 * look.SunSize, 16 * look.SunSize);

            context.DrawGeometry(new SolidColorBrush(C(look.Far)) { Opacity = 0.85 }, null,
                Geometry.Parse("M0,180 L60,140 L110,170 L190,110 L260,165 L330,125 L400,170 L480,140 V270 H0 Z"));
            context.DrawGeometry(new SolidColorBrush(C(look.Near)), null,
                Geometry.Parse("M0,215 L70,185 L150,210 L240,175 L330,212 L420,190 L480,206 V270 H0 Z"));
            var water = new LinearGradientBrush(
                Color.FromArgb(0, 0, 0, 0), Color.FromArgb(150, C(look.Water).R, C(look.Water).G, C(look.Water).B), 90);
            context.DrawRectangle(water, null, new Rect(0, 200, Width, 70));
        }

        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
