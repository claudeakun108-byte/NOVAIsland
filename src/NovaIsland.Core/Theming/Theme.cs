namespace NovaIsland.Core.Theming;

/// <summary>Where the picture behind the glass comes from.</summary>
public enum BackgroundSource
{
    /// <summary>The Windows wallpaper file. Nothing on screen is captured.</summary>
    Wallpaper,

    /// <summary>An image the user picked.</summary>
    Image,

    /// <summary>One colour the user picked.</summary>
    Color,

    /// <summary>A built-in scene.</summary>
    Preset,

    /// <summary>A blurred copy of the windows behind. The island is left out of screen captures.</summary>
    Live,
}

public sealed record Preset(string Name, Rgb Accent, Rgb Tint);

/// <summary>What the theme needs to know about the picture behind the glass.</summary>
public readonly record struct BackdropInfo(Rgb? Dominant, double Luminance)
{
    public static readonly BackdropInfo Unknown = new(null, 0.35);
}

/// <summary>Everything the glass material needs. Amounts are 0-1.</summary>
public sealed record Theme(
    Rgb Accent,
    Rgb TintTop,
    Rgb TintBottom,
    Rgb Glint,
    double BodyOpacity,
    double Scrim,
    double Border,
    double Highlight,
    double Shadow);

public static class ThemeBuilder
{
    /// <summary>WCAG contrast that white text must reach on the glass.</summary>
    public const double TextContrast = 4.5;

    public static readonly Rgb White = new(255, 255, 255);

    public static readonly IReadOnlyList<Preset> Presets =
    [
        new("Dark", new(0xA9, 0xBC, 0xFF), new(0x16, 0x18, 0x20)),
        new("Light", new(0x7F, 0xA2, 0xFF), new(0x58, 0x66, 0x82)),
        new("Aurora", new(0xB2, 0x98, 0xFF), new(0x37, 0x2B, 0x6B)),
        new("Sunset", new(0xFF, 0xA8, 0x80), new(0x5A, 0x2B, 0x47)),
        new("Ocean", new(0x6A, 0xCB, 0xFF), new(0x13, 0x3F, 0x60)),
        new("Rose", new(0xFF, 0xA0, 0xC8), new(0x5A, 0x26, 0x42)),
    ];

    public static Preset Find(string? name) =>
        Presets.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? Presets[2];

    /// <summary>
    /// Builds the material. The scrim is the least darkening that keeps white text readable on a backdrop of the
    /// given luminance; the user's overlay can only add to it.
    /// </summary>
    public static Theme Build(
        Rgb accent, Rgb tint, double transparency, double overlay, double backdropLuminance,
        double border, double highlight, double shadow)
    {
        var (hue, tintSaturation, lightness) = tint.ToHsl();
        // The glass is tinted, not painted: a saturated body (green or orange from a colourful wallpaper) looks like plastic.
        var saturation = Math.Min(tintSaturation, 0.32);
        var top = Rgb.FromHsl(hue, saturation, Math.Clamp(lightness * 1.1, 0.06, 0.34));
        var bottom = Rgb.FromHsl(hue + 8, saturation, Math.Clamp(lightness * 0.8, 0.04, 0.28));

        var (ah, asat, al) = accent.ToHsl();
        var bright = Rgb.FromHsl(ah, asat, Math.Clamp(al, 0.62, 0.84));
        var glint = Rgb.FromHsl(ah, Math.Min(1, asat), 0.65);

        // 0 transparency is dense; 1 lets most of the picture through.
        var body = 0.52 - (0.42 * Math.Clamp(transparency, 0, 1));
        var scrim = Math.Max(ReadableScrim(backdropLuminance, bottom, body), Math.Clamp(overlay, 0, 1) * 0.6);
        return new Theme(bright, top, bottom, glint, body, scrim,
            Math.Clamp(border, 0, 1), Math.Clamp(highlight, 0, 1), Math.Clamp(shadow, 0, 1));
    }

    /// <summary>Smallest scrim opacity so that white keeps <see cref="TextContrast"/> against the glass.</summary>
    public static double ReadableScrim(double backdropLuminance, Rgb tint, double bodyOpacity)
    {
        var grey = ToSrgb(Math.Clamp(backdropLuminance, 0, 1));
        var backdrop = new Rgb(grey, grey, grey);
        for (var scrim = 0.0; scrim <= 0.95; scrim += 0.01)
        {
            var total = 1 - ((1 - scrim) * (1 - bodyOpacity));
            if (Mix(backdrop, tint, total).ContrastWith(White) >= TextContrast)
            {
                return scrim;
            }
        }

        return 0.95;
    }

    /// <summary>Accent and tint from one sampled colour.</summary>
    public static (Rgb Accent, Rgb Tint) FromSource(Rgb source)
    {
        var (hue, saturation, _) = source.ToHsl();
        // The accent stays lively; the glass itself is only tinted. A strongly coloured body (a green or orange pill
        // taken from a colourful wallpaper) tires the eye, so the body keeps the hue but little of the saturation.
        return (Rgb.FromHsl(hue, Math.Clamp(saturation * 1.1, 0.45, 0.85), 0.72),
            Rgb.FromHsl(hue, Math.Clamp(saturation * 0.4, 0.06, 0.2), 0.19));
    }

    private static byte ToSrgb(double linear)
    {
        var v = linear <= 0.0031308 ? 12.92 * linear : (1.055 * Math.Pow(linear, 1 / 2.4)) - 0.055;
        return (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);
    }

    private static Rgb Mix(Rgb a, Rgb b, double amount) => new(
        (byte)(a.R + ((b.R - a.R) * amount)), (byte)(a.G + ((b.G - a.G) * amount)), (byte)(a.B + ((b.B - a.B) * amount)));
}
