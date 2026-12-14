namespace NovaIsland.Core.Rendering;

/// <summary>
/// Turns a BGRA screen capture into a small frosted image: average down, box blur twice, lift saturation.
/// The view stretches the result back up, so the work stays tiny.
/// </summary>
public static class BackdropBlur
{
    public const int Factor = 8;

    public static (int Width, int Height) OutputSize(int width, int height) =>
        (Math.Max(1, width / Factor), Math.Max(1, height / Factor));

    public static int[] Process(ReadOnlySpan<int> source, int width, int height)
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

        var temporary = new int[small.Length];
        for (var pass = 0; pass < 2; pass++)
        {
            Blur(small, temporary, w, h, horizontal: true);
            Blur(temporary, small, w, h, horizontal: false);
        }

        for (var i = 0; i < small.Length; i++)
        {
            small[i] = Saturate(small[i]);
        }

        return small;
    }

    private static void Blur(int[] from, int[] to, int width, int height, bool horizontal)
    {
        const int radius = 2;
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

                const int count = (radius * 2) + 1;
                to[(y * width) + x] = Pack(r / count, g / count, b / count);
            }
        }
    }

    private static int Saturate(int p)
    {
        int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
        var grey = ((r * 3) + (g * 6) + b) / 10;
        return Pack(Boost(r, grey), Boost(g, grey), Boost(b, grey));
    }

    private static int Boost(int channel, int grey) => Math.Clamp(grey + ((channel - grey) * 3 / 2), 0, 255);

    private static int Pack(int r, int g, int b) => unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
}
