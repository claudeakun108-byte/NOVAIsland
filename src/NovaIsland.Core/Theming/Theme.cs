namespace NovaIsland.Core.Theming;

public enum ThemeMode
{
    Adaptive,
    Preset,
    Manual,
}

public sealed record Preset(string Name, Rgb Accent, Rgb Tint);

/// <summary>Everything the glass material needs. Amounts are 0-1.</summary>
public sealed record Theme(
    Rgb Accent,
    Rgb TintTop,
    Rgb TintBottom,
    Rgb Glint,
    double BodyOpacity,
    double Border,
    double Highlight,
    double Shadow);

public static class ThemeBuilder
{
    public static readonly Rgb White = new(255, 255, 255);

    public static readonly IReadOnlyList<Preset> Presets =
    [
        new("Midnight", new(0x5C, 0xA8, 0xFF), new(0x12, 0x1E, 0x46)),
        new("Aurora", new(0xA9, 0x8B, 0xFF), new(0x2A, 0x1C, 0x5C)),
        new("Obsidian", new(0xC9, 0xD1, 0xDC), new(0x0B, 0x0C, 0x0F)),
        new("Arctic", new(0xA8, 0xE1, 0xFF), new(0x2B, 0x44, 0x5C)),
        new("Emerald", new(0x4F, 0xE0, 0xA8), new(0x0B, 0x35, 0x2C)),
        new("Sunset", new(0xFF, 0x9E, 0x6B), new(0x4C, 0x1E, 0x34)),
        new("Rose", new(0xFF, 0x9C, 0xC4), new(0x47, 0x1F, 0x36)),
    ];

    public static Preset Find(string? name) =>
        Presets.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? Presets[0];

    /// <summary>Builds the material. Colours are corrected so white text and the accent stay readable.</summary>
    public static Theme Build(
        Rgb accent, Rgb tint, double transparency, double border, double highlight, double shadow)
    {
        var (hue, saturation, lightness) = tint.ToHsl();
        var top = Readable(Rgb.FromHsl(hue, saturation, Math.Clamp(lightness * 1.18, 0.03, 0.34)));
        var bottom = Readable(Rgb.FromHsl(hue + 12, saturation, Math.Clamp(lightness * 0.62, 0.02, 0.24)));

        var (ah, asat, al) = accent.ToHsl();
        var bright = Rgb.FromHsl(ah, asat, Math.Clamp(al, 0.6, 0.82));
        var glint = Rgb.FromHsl(ah, Math.Min(1, asat * 1.1), 0.6);

        // 0 transparency is nearly solid; 1 still keeps enough tint to read on a white window.
        var opacity = 0.94 - (0.46 * Math.Clamp(transparency, 0, 1));
        return new Theme(bright, top, bottom, glint, opacity,
            Math.Clamp(border, 0, 1), Math.Clamp(highlight, 0, 1), Math.Clamp(shadow, 0, 1));
    }

    /// <summary>A theme from one sampled colour, for wallpapers.</summary>
    public static (Rgb Accent, Rgb Tint) FromSource(Rgb source)
    {
        var (hue, saturation, _) = source.ToHsl();
        return (Rgb.FromHsl(hue, Math.Clamp(saturation * 1.25, 0.55, 0.95), 0.68),
            Rgb.FromHsl(hue, Math.Clamp(saturation, 0.3, 0.65), 0.17));
    }

    private static Rgb Readable(Rgb colour)
    {
        var (hue, saturation, lightness) = colour.ToHsl();
        while (colour.ContrastWith(White) < 7 && lightness > 0.02)
        {
            lightness -= 0.01;
            colour = Rgb.FromHsl(hue, saturation, lightness);
        }

        return colour;
    }
}
