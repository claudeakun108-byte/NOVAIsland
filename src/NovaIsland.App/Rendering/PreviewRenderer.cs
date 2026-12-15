using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NovaIsland.App.Animations;
using NovaIsland.App.Theming;
using NovaIsland.App.Views;
using NovaIsland.Core.Island;
using NovaIsland.Core.Rendering;
using NovaIsland.Core.Settings;
using NovaIsland.Core.Theming;

namespace NovaIsland.App.Rendering;

/// <summary>
/// Renders the real views with sample values over drawn wallpapers into PNG sheets. Wallpapers are blurred with
/// the same code as the app, and adaptive themes are derived from the drawn wallpaper, as at run time.
/// </summary>
internal static class PreviewRenderer
{
    private const int TileWidth = 760;

    private sealed record Tile(
        string Label, IslandState State, Action<IslandViewModel>? Setup = null, int Wallpaper = 0, int Height = 0);

    public static void Render(string directory)
    {
        Directory.CreateDirectory(directory);
        var preview = (IslandViewModel v) => { v.Music.StartPreviewCommand.Execute(null); v.Music.Advance(TimeSpan.FromSeconds(11)); };
        var prayer = (IslandViewModel v) => { v.Prayer.StartPreviewCommand.Execute(null); v.Prayer.Update(Now); };
        var tab = (string name) => (IslandViewModel _) => { };

        Sheet(directory, "compact", 2, 130,
        [
            new("Compact: idle", IslandState.Compact),
            new("Compact: musik aktif", IslandState.Compact, preview),
            new("Compact: pengingat salat (contoh)", IslandState.Compact, prayer),
            new("Notifikasi", IslandState.Notification, v => v.ApplyPower(92, true)),
            new("Compact di wallpaper hangat", IslandState.Compact, null, 1),
            new("Compact di wallpaper hijau", IslandState.Compact, preview, 2),
        ]);
        Sheet(directory, "expanded", 2, 380,
        [
            new("Expanded: Beranda", IslandState.Home),
            new("Expanded: Sistem", IslandState.System),
            new("Expanded: Salat (contoh)", IslandState.Prayer, prayer),
            new("Expanded: Beranda dengan musik", IslandState.Home, preview, 1),
        ]);
        Sheet(directory, "music", 2, 380,
        [
            new("Musik (contoh)", IslandState.Music, preview),
            new("Lirik (contoh)", IslandState.Lyrics, preview),
            new("Musik, lagu 2 (warna hijau)", IslandState.Music, v => { preview(v); v.Music.NextCommand.Execute(null); }, 2),
            new("Musik, lagu 3 (warna hangat)", IslandState.Music, v => { preview(v); v.Music.NextCommand.Execute(null); v.Music.NextCommand.Execute(null); }, 1),
            new("Musik (kosong)", IslandState.Music),
            new("Lirik (kosong)", IslandState.Lyrics),
        ]);
        Sheet(directory, "settings", 2, 540,
        [
            new("Latar & Tema: wallpaper", IslandState.Settings, null, 1),
            new("Latar & Tema: gambar sendiri", IslandState.Settings, v => { v.Settings.Source = BackgroundSource.Image; Custom = true; }, 2),
            new("Latar & Tema: preset", IslandState.Settings, v => { v.Settings.Source = BackgroundSource.Preset; v.Settings.Preset = "Sunset"; }),
            new("Latar & Tema: warna solid", IslandState.Settings, v => { v.Settings.Source = BackgroundSource.Color; v.Settings.BackgroundColor = "#3B6FD6"; }),
            new("Kaca", IslandState.Settings, v => SelectTab(v, "TabGlass")),
            new("Tata letak", IslandState.Settings, v => SelectTab(v, "TabLayout")),
        ]);

        var themes = new List<Tile>();
        foreach (var p in ThemeBuilder.Presets)
        {
            var name = p.Name;
            themes.Add(new($"Preset {name}", IslandState.Home, v => { v.Settings.Source = BackgroundSource.Preset; v.Settings.Preset = name; }, 0, 330));
        }

        themes.Add(new("Wallpaper Windows (biru)", IslandState.Home, null, 0, 330));
        themes.Add(new("Wallpaper Windows (hangat)", IslandState.Home, null, 1, 330));
        themes.Add(new("Wallpaper Windows (hijau)", IslandState.Home, null, 2, 330));
        themes.Add(new("Gambar sendiri", IslandState.Home, v => { v.Settings.Source = BackgroundSource.Image; Custom = true; }, 0, 330));
        Sheet(directory, "themes", 2, 330, themes);
    }

    [ThreadStatic] private static bool Custom;

    private static readonly DateTime Now = new(2026, 12, 14, 17, 27, 45);

    private static void SelectTab(IslandViewModel _, string name) => PendingTab = name;

    [ThreadStatic] private static string? PendingTab;

    private static void Sheet(string directory, string name, int columns, int rowHeight, IReadOnlyList<Tile> tiles)
    {
        var rows = (tiles.Count + columns - 1) / columns;
        var width = TileWidth * columns;
        var height = rowHeight * rows;
        var wallpapers = Enumerable.Range(0, 3).Select(i => DrawWallpaper(i, width, height)).ToArray();
        var canvas = new Canvas { Width = width, Height = height };
        var wallpaperIndex = tiles.Count > 0 ? tiles[0].Wallpaper : 0;
        canvas.Children.Add(new Image { Source = wallpapers[0], Width = width, Height = height });

        for (var i = 0; i < tiles.Count; i++)
        {
            var tile = tiles[i];
            var x = (i % columns) * TileWidth;
            var y = (i / columns) * rowHeight;
            var paper = wallpapers[tile.Wallpaper];
            // Each tile sits on its own wallpaper so the adaptive colour differs.
            var backdrop = new Image { Source = new CroppedBitmap(paper, new Int32Rect(x, y, TileWidth, rowHeight)), Width = TileWidth, Height = rowHeight };
            Canvas.SetLeft(backdrop, x);
            Canvas.SetTop(backdrop, y);
            canvas.Children.Add(backdrop);

            PendingTab = null;
            var view = CreateView(tile, paper, x, y, rowHeight);
            Canvas.SetLeft(view, x);
            Canvas.SetTop(view, y);
            canvas.Children.Add(view);

            var title = new TextBlock
            {
                Text = tile.Label, Foreground = Brushes.White, FontSize = 12, FontWeight = FontWeights.SemiBold,
                Width = TileWidth, TextAlignment = TextAlignment.Center,
            };
            Canvas.SetLeft(title, x);
            Canvas.SetTop(title, y + rowHeight - 22);
            canvas.Children.Add(title);
        }

        _ = wallpaperIndex;
        canvas.Measure(new Size(width, height));
        canvas.Arrange(new Rect(0, 0, width, height));
        canvas.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        canvas.UpdateLayout();

        var bitmap = new RenderTargetBitmap(width * 3 / 2, height * 3 / 2, 144, 144, PixelFormats.Pbgra32);
        bitmap.Render(canvas);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(directory, $"design-{name}.png"));
        encoder.Save(file);
    }

    private static IslandView CreateView(Tile tile, BitmapSource paper, int x, int y, int rowHeight)
    {
        var viewModel = new IslandViewModel();
        viewModel.UpdateClock(Now);
        viewModel.Status.UpdatePower(92, false);
        foreach (var sample in new double[] { 8, 12, 9, 22, 15, 11, 30, 18, 14, 10, 24, 13, 9, 16, 12, 7, 11, 9 })
        {
            viewModel.Status.AddCpuSample(sample);
        }

        tile.Setup?.Invoke(viewModel);
        switch (tile.State)
        {
            case IslandState.Home: viewModel.OpenCommand.Execute(null); break;
            case IslandState.Music: viewModel.ShowMusicCommand.Execute(null); break;
            case IslandState.Lyrics: viewModel.ShowLyricsCommand.Execute(null); break;
            case IslandState.Prayer: viewModel.ShowPrayerCommand.Execute(null); break;
            case IslandState.System: viewModel.ShowSystemCommand.Execute(null); break;
            case IslandState.Settings: viewModel.ShowSettingsCommand.Execute(null); break;
        }

        var (pixels, w, h) = Wallpaper.Pixels(paper);
        var settings = viewModel.Settings;
        WallpaperImage picture;
        if (settings.Source == BackgroundSource.Preset)
        {
            picture = Scenes.Image(settings.Preset);
        }
        else if (settings.Source == BackgroundSource.Color)
        {
            picture = Wallpaper.Solid("c", Rgb.Parse(settings.BackgroundColor, default));
        }
        else if (settings.Source == BackgroundSource.Image)
        {
            // Stands in for a picture the user chose: a photo-like scene drawn at runtime.
            picture = Scenes.Image("Ocean");
        }
        else
        {
            picture = new WallpaperImage("w", pixels, w, h, PaletteExtractor.Dominant(pixels), PaletteExtractor.Brightness(pixels));
        }

        Custom = false;
        var theme = settings.ResolveTheme(picture.Info);
        var view = new IslandView();
        view.Attach(viewModel, () => MotionProfile.Still);
        view.ApplyTheme(theme);
        view.SetPreview(Wallpaper.ToBitmap(picture));

        // Same mapping as the app: wallpapers line up with the screen, everything else fills the window.
        var width = TileWidth;
        var height = (int)IslandGeometry.HostHeight;
        var (ow, oh) = BackdropBlur.OutputSize(width, height);
        int[] blurred = settings.Source == BackgroundSource.Wallpaper
            ? BackdropBlur.FromWallpaper(pixels, w, h, w, h, x, y, width, Math.Min(height, rowHeight), ow, oh, settings.Blur)
            : BackdropBlur.FromWallpaper(picture.Pixels, picture.Width, picture.Height, width, height, 0, 0, width, height, ow, oh, settings.Blur);
        view.SetBackdrop(BitmapSource.Create(ow, oh, 96, 96, PixelFormats.Bgra32, null, blurred, ow * 4));

        view.Show(tile.State, animate: false);
        if (PendingTab is { } tab && view.SettingsPage.FindName(tab) is RadioButton radio)
        {
            radio.IsChecked = true;
        }

        return view;
    }

    private static BitmapSource DrawWallpaper(int variant, int width, int height)
    {
        var (a, b, c, d, e) = variant switch
        {
            1 => ("#F2A65A", "#4A1B3A", "#FF7A59", "#8E2C57", "#FFD9A0"),
            2 => ("#7BD3A0", "#0C3B33", "#2FAE7E", "#145C4C", "#D6FFE9"),
            _ => ("#8FB4F4", "#141B55", "#4F7BFF", "#213AB8", "#E3ECFF"),
        };
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var sky = new LinearGradientBrush(Hex(a), Hex(b), new Point(0, 0), new Point(1, 1));
            context.DrawRectangle(sky, null, new Rect(0, 0, width, height));
            var s = height / 1180.0;
            Wave(context, $"M0,{420 * s} C{300},{150 * s} {520},{640 * s} {820},{330 * s} S{1250},{120 * s} {width},{260 * s} V{560 * s} C{1100},{420 * s} {900},{820 * s} {560},{640 * s} S{150},{600 * s} 0,{760 * s} Z", c, 0.5);
            Wave(context, $"M0,{height * 0.7} C{280},{height * 0.52} {560},{height * 0.85} {900},{height * 0.62} S{1300},{height * 0.55} {width},{height * 0.6} V{height} H0 Z", d, 0.55);
            Wave(context, $"M{width * 0.5},0 C{width * 0.64},{height * 0.2} {width * 0.8},{height * 0.1} {width},{height * 0.35} V0 Z", e, 0.4);
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static Color Hex(string value) => (Color)ColorConverter.ConvertFromString(value);

    private static void Wave(DrawingContext context, string path, string colour, double opacity) => context.DrawGeometry(
        new SolidColorBrush(Hex(colour)) { Opacity = opacity }, null, Geometry.Parse(path.Replace(',', ' ').Replace("  ", " ")));
}
