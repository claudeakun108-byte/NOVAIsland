namespace NovaIsland.Core.Theming;

public static class PaletteExtractor
{
    private const int Buckets = 24;

    /// <summary>
    /// Relative luminance that most of the image stays below (85th percentile), so bright patches are not
    /// ignored when deciding how much the glass must darken for readable text.
    /// </summary>
    public static double Brightness(ReadOnlySpan<int> pixels)
    {
        if (pixels.IsEmpty)
        {
            return 0.35;
        }

        var step = Math.Max(1, pixels.Length / 4096);
        var values = new List<double>(4096);
        for (var i = 0; i < pixels.Length; i += step)
        {
            var p = pixels[i];
            values.Add(new Rgb((byte)(p >> 16), (byte)(p >> 8), (byte)p).Luminance);
        }

        values.Sort();
        return values[Math.Min(values.Count - 1, (int)(values.Count * 0.85))];
    }

    /// <summary>
    /// The most prominent colourful hue of a BGRA image, weighted towards saturated mid-tones. Returns null for
    /// an image with practically no colour, so the caller can keep its default.
    /// </summary>
    public static Rgb? Dominant(ReadOnlySpan<int> pixels)
    {
        var weight = new double[Buckets];
        var red = new double[Buckets];
        var green = new double[Buckets];
        var blue = new double[Buckets];
        var step = Math.Max(1, pixels.Length / 4096);
        var samples = 0;

        for (var i = 0; i < pixels.Length; i += step)
        {
            var p = pixels[i];
            var colour = new Rgb((byte)(p >> 16), (byte)(p >> 8), (byte)p);
            var (hue, saturation, lightness) = colour.ToHsl();
            samples++;
            if (saturation < 0.12 || lightness is < 0.1 or > 0.92)
            {
                continue;
            }

            var bucket = (int)(hue / 360 * Buckets) % Buckets;
            var w = saturation * (1 - Math.Abs(lightness - 0.55));
            weight[bucket] += w;
            red[bucket] += colour.R * w;
            green[bucket] += colour.G * w;
            blue[bucket] += colour.B * w;
        }

        var best = 0;
        for (var i = 1; i < Buckets; i++)
        {
            if (weight[i] > weight[best])
            {
                best = i;
            }
        }

        if (weight[best] <= samples * 0.01)
        {
            return null;
        }

        return new Rgb(
            (byte)(red[best] / weight[best]), (byte)(green[best] / weight[best]), (byte)(blue[best] / weight[best]));
    }
}
