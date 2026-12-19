namespace NovaIsland.Core.Rendering;

/// <summary>
/// Makes a small frosted BGRA image: average down, box blur twice, tone saturation down so a vivid wallpaper does not tint the glass. The view stretches the
/// result back up, so the work stays tiny. Strength is 0-1.
/// </summary>
public static class BackdropBlur
{
    public const int Factor = 8;

    public static (int Width, int Height) OutputSize(int width, int height) =>
        (Math.Max(1, width / Factor), Math.Max(1, height / Factor));

    /// <summary>For a capture at full size.</summary>
    public static int[] Process(ReadOnlySpan<int> source, int width, int height, double strength = 0.6)
    {
        var (w, h) = OutputSize(width, height);
        var small = new int[w * h];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                int r = 0, g = 0, b = 0, n = 0;
                for (var sy = y * Factor; sy < Math.Min(height, (y + 1) * Factor); sy += 2)
                {
                    for (var sx = x * Factor; sx < Math.Min(width, (x + 1) * Factor); sx += 2)
                    {
                        var p = source[(sy * width) + sx];
                        r += (p >> 16) & 255;
                        g += (p >> 8) & 255;
                        b += p & 255;
                        n++;
                    }
                }

                small[(y * w) + x] = Pack(r / n, g / n, b / n);
            }
        }

        Frost(small, w, h, strength);
        return small;
    }

    /// <summary>
    /// Takes the part of a wallpaper that lies behind a screen rectangle, assuming Windows' "Fill" style
    /// (scaled to cover the monitor and centred). The rectangle is relative to the monitor.
    /// </summary>
    public static int[] FromWallpaper(
        ReadOnlySpan<int> wallpaper, int imageWidth, int imageHeight,
        double monitorWidth, double monitorHeight,
        double left, double top, double width, double height,
        int outputWidth, int outputHeight, double strength)
    {
        var scale = Math.Max(monitorWidth / imageWidth, monitorHeight / imageHeight);
        var offsetX = ((imageWidth * scale) - monitorWidth) / 2;
        var offsetY = ((imageHeight * scale) - monitorHeight) / 2;
        var result = new int[outputWidth * outputHeight];
        for (var y = 0; y < outputHeight; y++)
        {
            var sy = (int)((top + ((y + 0.5) * height / outputHeight) + offsetY) / scale);
            for (var x = 0; x < outputWidth; x++)
            {
                var sx = (int)((left + ((x + 0.5) * width / outputWidth) + offsetX) / scale);
                result[(y * outputWidth) + x] = wallpaper[
                    (Math.Clamp(sy, 0, imageHeight - 1) * imageWidth) + Math.Clamp(sx, 0, imageWidth - 1)];
            }
        }

        Frost(result, outputWidth, outputHeight, strength);
        return result;
    }

    private static void Frost(int[] image, int width, int height, double strength)
    {
        var radius = (int)Math.Round(Math.Clamp(strength, 0, 1) * 4);
        if (radius > 0)
        {
            var temporary = new int[image.Length];
            for (var pass = 0; pass < 2; pass++)
            {
                Blur(image, temporary, width, height, radius, horizontal: true);
                Blur(temporary, image, width, height, radius, horizontal: false);
            }
        }

        for (var i = 0; i < image.Length; i++)
        {
            image[i] = Saturate(image[i]);
        }
    }

    private static void Blur(int[] from, int[] to, int width, int height, int radius, bool horizontal)
    {
        var count = (radius * 2) + 1;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                int r = 0, g = 0, b = 0;
                for (var k = -radius; k <= radius; k++)
                {
                    var sx = horizontal ? Math.Clamp(x + k, 0, width - 1) : x;
                    var sy = horizontal ? y : Math.Clamp(y + k, 0, height - 1);
                    var p = from[(sy * width) + sx];
                    r += (p >> 16) & 255;
                    g += (p >> 8) & 255;
                    b += p & 255;
                }

                to[(y * width) + x] = Pack(r / count, g / count, b / count);
            }
        }
    }

    /// <summary>Share of the wallpaper's colour that stays in the glass (1 = unchanged).</summary>
    public const double ColourKept = 0.65;

    private static int Saturate(int p)
    {
        int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
        var grey = ((r * 3) + (g * 6) + b) / 10;
        return Pack(Tone(r, grey), Tone(g, grey), Tone(b, grey));
    }

    private static int Tone(int channel, int grey) => Math.Clamp(grey + (int)Math.Round((channel - grey) * ColourKept), 0, 255);

    private static int Pack(int r, int g, int b) => unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
}
