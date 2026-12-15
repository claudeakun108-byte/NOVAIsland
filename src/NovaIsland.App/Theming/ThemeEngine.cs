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
        target["Theme.AccentSoft"] = Solid(accent, 0.22);
        target["Theme.OnAccent"] = Solid(bottom);
        target["Theme.Body"] = Gradient(new Point(0, 0), new Point(0.7, 1),
            (WithAlpha(top, theme.BodyOpacity - 0.1), 0),
            (WithAlpha(bottom, theme.BodyOpacity), 0.6),
            (WithAlpha(top, theme.BodyOpacity - 0.04), 1));
        // Without a blurred backdrop the body has to be denser to stay readable.
        var bare = Math.Min(0.97, theme.BodyOpacity + 0.2);
        target["Theme.BodyBare"] = Gradient(new Point(0, 0), new Point(0.7, 1),
            (WithAlpha(top, bare), 0), (WithAlpha(bottom, bare), 0.65), (WithAlpha(top, bare), 1));
        target["Theme.Opaque"] = Solid(bottom);

        var rim = theme.Border;
        target["Theme.Rim"] = Gradient(new Point(0, 0), new Point(0.35, 1),
            (White(0.18 + (0.66 * rim)), 0),
            (White(0.04 + (0.16 * rim)), 0.4),
            (White(0.02 + (0.08 * rim)), 0.75),
            (WithAlpha(accent, 0.1 + (0.5 * rim)), 1));

        var light = theme.Highlight;
        target["Theme.Sheen"] = Gradient(new Point(0, 0), new Point(0, 1),
            (White(0.22 * light), 0), (White(0.05 * light), 0.22), (White(0), 0.5));
        target["Theme.Refraction"] = Gradient(new Point(0, 0), new Point(1, 1),
            (White(0), 0.18), (White(0.09 * light), 0.3), (White(0.015 * light), 0.38),
            (White(0), 0.62), (WithAlpha(accent, 0.11 * light), 0.86), (White(0), 1));
        target["Theme.GlintTop"] = Radial(new Point(0.06, 0), 0.4, 0.75, WithAlpha(glint, 0.34 * light));
        target["Theme.GlintBottom"] = Radial(new Point(0.94, 1.08), 0.55, 0.8, WithAlpha(glint, 0.48 * light));
        target["Theme.ShadowOpacity"] = theme.Shadow * 2;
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
