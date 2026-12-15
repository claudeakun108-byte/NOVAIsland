using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NovaIsland.App.Theming;

/// <summary>Drawn stand-in album covers for the preview tracks, in three clearly different colours.</summary>
public static class SampleArtwork
{
    private static readonly (string Top, string Middle, string Sun, string Land)[] Palettes =
    [
        ("#2C2E7A", "#B46BC9", "#FFD2C2", "#1C1645"),
        ("#0B3B3A", "#2FAE7E", "#E4FFD9", "#062A22"),
        ("#4A1220", "#E8703A", "#FFE3A6", "#2A0A12"),
    ];

    private static readonly BitmapSource?[] Cache = new BitmapSource?[Palettes.Length];

    public static BitmapSource Get(int index) => Cache[index % Cache.Length] ??= Draw(Palettes[index % Palettes.Length]);

    private static BitmapSource Draw((string Top, string Middle, string Sun, string Land) palette)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var sky = new LinearGradientBrush(Parse(palette.Top), Parse(palette.Middle), 90);
            context.DrawRectangle(sky, null, new Rect(0, 0, 256, 256));
            var halo = new RadialGradientBrush(Parse(palette.Sun), Color.FromArgb(0, 255, 255, 255));
            context.DrawEllipse(halo, null, new Point(160, 140), 96, 96);
            context.DrawEllipse(new SolidColorBrush(Parse(palette.Sun)), null, new Point(160, 140), 34, 34);
            var far = new SolidColorBrush(Parse(palette.Land)) { Opacity = 0.7 };
            context.DrawGeometry(far, null, Geometry.Parse("M0,176 C50,132 92,150 128,178 S210,150 256,160 V256 H0 Z"));
            context.DrawGeometry(new SolidColorBrush(Parse(palette.Land)), null,
                Geometry.Parse("M0,214 C40,190 96,190 140,212 S220,226 256,196 V256 H0 Z"));
        }

        var bitmap = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static Color Parse(string value) => (Color)ColorConverter.ConvertFromString(value);
}
