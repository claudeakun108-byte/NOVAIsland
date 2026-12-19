using System.Windows;
using System.Windows.Media;
using NovaIsland.Core.Theming;

namespace NovaIsland.App.Theming;

/// <summary>
/// Turns a <see cref="Theme"/> into brushes under fixed keys. Views use DynamicResource, so writing them into
/// an element's resources restyles everything below it at once.
/// </summary>
public static class ThemeEngine
{
    public static void Apply(ResourceDictionary target, Theme theme)
    {
        var accent = ToColor(theme.Accent);
        var glint = ToColor(theme.Glint);
        var top = ToColor(theme.TintTop);
        var bottom = ToColor(theme.TintBottom);

        target["Theme.Accent"] = Solid(accent);
        target["Theme.AccentSoft"] = Solid(accent, 0.26);
        target["Theme.OnAccent"] = Solid(bottom);
        // Light glass: the picture behind stays visible. The scrim keeps white text readable on bright pictures.
        target["Theme.Scrim"] = Solid(bottom, theme.Scrim);
        target["Theme.Body"] = Gradient(new Point(0, 0), new Point(0.6, 1),
            (WithAlpha(top, theme.BodyOpacity + 0.06), 0),
            (WithAlpha(bottom, theme.BodyOpacity), 0.7),
            (WithAlpha(bottom, theme.BodyOpacity + 0.03), 1));
        // Without a picture behind (fallback), the body has to be dense to stay readable.
        target["Theme.BodyBare"] = Gradient(new Point(0, 0), new Point(0.6, 1),
            (WithAlpha(top, 0.9), 0), (WithAlpha(bottom, 0.88), 1));
        target["Theme.Opaque"] = Solid(bottom);

        var rim = theme.Border;
        target["Theme.Rim"] = Gradient(new Point(0, 0), new Point(0.35, 1),
            (White(0.08 + (0.36 * rim)), 0),
            (White(0.03 + (0.08 * rim)), 0.45),
            (White(0.02 + (0.06 * rim)), 1));

        var light = theme.Highlight;
        target["Theme.Sheen"] = Gradient(new Point(0, 0), new Point(0, 1),
            (White(0.14 * light), 0), (White(0.03 * light), 0.25), (White(0), 0.5));
        target["Theme.Refraction"] = Gradient(new Point(0, 0), new Point(1, 1),
            (White(0), 0.2), (White(0.05 * light), 0.32), (White(0), 0.45));
        target["Theme.GlintTop"] = Radial(new Point(0.08, 0), 0.4, 0.7, WithAlpha(glint, 0.1 * light));
        target["Theme.GlintBottom"] = Radial(new Point(0.94, 1.08), 0.5, 0.7, WithAlpha(glint, 0.12 * light));
        target["Theme.ShadowOpacity"] = theme.Shadow * 1.6;
        target["Theme.Mark"] = Gradient(new Point(0, 1), new Point(1, 0),
            (ToColor(Rgb.FromHsl(theme.Glint.ToHsl().Hue - 20, 0.9, 0.58)), 0),
            (accent, 0.6),
            (Mix(accent, Colors.White, 0.55), 1));
    }

    /// <summary>Accent used by the media views: the artwork's colour, or the theme's when there is none.</summary>
    public static void ApplyMedia(ResourceDictionary target, Theme theme, Rgb? artwork)
    {
        var source = artwork is { } a ? ThemeBuilder.FromSource(a).Accent : theme.Accent;
        var colour = ToColor(source);
        target["Music.Accent"] = Solid(colour);
        target["Music.OnAccent"] = Solid(ToColor(Rgb.FromHsl(source.ToHsl().Hue, 0.5, 0.1)));
        target["Music.Wash"] = Radial(new Point(0.16, 0.42), 0.55, 0.85, WithAlpha(colour, artwork is null ? 0.1 : 0.34));
        target["Music.Glow"] = Radial(new Point(0.5, 0.5), 0.5, 0.5, WithAlpha(colour, artwork is null ? 0.12 : 0.55));
        target["Music.Row"] = Gradient(new Point(0, 0), new Point(1, 0),
            (WithAlpha(colour, 0.32), 0), (WithAlpha(colour, 0), 1));
    }

    public static Color ToColor(Rgb colour) => Color.FromRgb(colour.R, colour.G, colour.B);

    private static Color WithAlpha(Color colour, double alpha) =>
        Color.FromArgb((byte)Math.Clamp(alpha * 255, 0, 255), colour.R, colour.G, colour.B);

    private static Color White(double alpha) => WithAlpha(Colors.White, alpha);

    private static Color Mix(Color a, Color b, double amount) => Color.FromRgb(
        (byte)(a.R + ((b.R - a.R) * amount)), (byte)(a.G + ((b.G - a.G) * amount)), (byte)(a.B + ((b.B - a.B) * amount)));

    private static SolidColorBrush Solid(Color colour, double alpha = 1)
    {
        var brush = new SolidColorBrush(WithAlpha(colour, alpha));
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush Gradient(Point start, Point end, params (Color Colour, double Offset)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = start, EndPoint = end };
        foreach (var (colour, offset) in stops)
        {
            brush.GradientStops.Add(new GradientStop(colour, offset));
        }

        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush Radial(Point centre, double radiusX, double radiusY, Color colour)
    {
        var brush = new RadialGradientBrush
        {
            Center = centre, GradientOrigin = centre, RadiusX = radiusX, RadiusY = radiusY,
        };
        brush.GradientStops.Add(new GradientStop(colour, 0));
        brush.GradientStops.Add(new GradientStop(WithAlpha(colour, 0), 1));
        brush.Freeze();
        return brush;
    }
}
