using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NovaIsland.App.Views;
using NovaIsland.Core.Island;
using NovaIsland.Core.Rendering;

namespace NovaIsland.App.Rendering;

/// <summary>
/// Renders the real views, with sample values, over a drawn wallpaper into one design sheet. The wallpaper is
/// blurred with the same code as the live backdrop.
/// </summary>
internal static class PreviewRenderer
{
    private const int Width = 1440;
    private const int Height = 1180;
    private const int TileHeight = 292;

    public static void Render(string directory)
    {
        var wallpaper = DrawWallpaper();
        var canvas = new Canvas { Width = Width, Height = Height };
        canvas.Children.Add(new Image { Source = wallpaper, Width = Width, Height = Height });

        (string Label, IslandState State, bool Preview)[] tiles =
        [
            ("Compact", IslandState.Compact, false), ("Notifikasi", IslandState.Notification, false),
            ("Expanded", IslandState.Home, false), ("Music (contoh)", IslandState.Music, true),
            ("Lyrics (contoh)", IslandState.Lyrics, true), ("Prayer (contoh)", IslandState.Prayer, true),
            ("Pengaturan", IslandState.Settings, false), ("Music (kosong)", IslandState.Music, false),
        ];

        for (var i = 0; i < tiles.Length; i++)
        {
            var (label, state, preview) = tiles[i];
            var x = (i % 2) * (int)IslandGeometry.HostWidth;
            var y = (i / 2) * TileHeight;
            var view = CreateView(state, preview);
            view.SetBackdrop(Blurred(wallpaper, x, y));
            Canvas.SetLeft(view, x);
            Canvas.SetTop(view, y);
            canvas.Children.Add(view);

            var title = new TextBlock
            {
                Text = label,
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Width = IslandGeometry.HostWidth,
                TextAlignment = TextAlignment.Center,
            };
            Canvas.SetLeft(title, x);
            Canvas.SetTop(title, y + IslandGeometry.TopMargin + IslandGeometry.For(state).Height + 14);
            canvas.Children.Add(title);
        }

        canvas.Measure(new Size(Width, Height));
        canvas.Arrange(new Rect(0, 0, Width, Height));
        canvas.UpdateLayout();
        // Let data bindings and triggers settle before drawing.
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        canvas.UpdateLayout();

        var bitmap = new RenderTargetBitmap(Width * 3 / 2, Height * 3 / 2, 144, 144, PixelFormats.Pbgra32);
        bitmap.Render(canvas);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(directory);
        using var file = File.Create(Path.Combine(directory, "design-sheet.png"));
        encoder.Save(file);
    }

    private static IslandView CreateView(IslandState state, bool preview)
    {
        var viewModel = new IslandViewModel();
        var now = new DateTime(2026, 12, 14, 17, 27, 45);
        viewModel.UpdateClock(now);
        viewModel.Status.UpdatePower(92, false);
        foreach (var sample in new double[] { 8, 12, 9, 22, 15, 11, 30, 18, 14, 10, 24, 13, 9, 16, 12, 7, 11, 9 })
        {
            viewModel.Status.AddCpuSample(sample);
        }

        if (preview)
        {
            viewModel.Music.StartPreviewCommand.Execute(null);
            viewModel.Music.Advance(TimeSpan.FromSeconds(11));
            viewModel.Prayer.StartPreviewCommand.Execute(null);
            viewModel.Prayer.Update(now);
        }

        switch (state)
        {
            case IslandState.Home: viewModel.OpenCommand.Execute(null); break;
            case IslandState.Music: viewModel.ShowMusicCommand.Execute(null); break;
            case IslandState.Lyrics: viewModel.ShowLyricsCommand.Execute(null); break;
            case IslandState.Prayer: viewModel.ShowPrayerCommand.Execute(null); break;
            case IslandState.Settings: viewModel.ShowSettingsCommand.Execute(null); break;
            case IslandState.Notification: viewModel.ApplyPower(92, true); break;
        }

        var view = new IslandView { DataContext = viewModel };
        view.Show(state, animate: false);
        return view;
    }

    private static BitmapSource Blurred(BitmapSource wallpaper, int x, int y)
    {
        var width = (int)IslandGeometry.HostWidth;
        var height = Math.Min((int)IslandGeometry.HostHeight, Height - y);
        var pixels = new int[width * (int)IslandGeometry.HostHeight];
        wallpaper.CopyPixels(new Int32Rect(x, y, width, height), pixels, width * 4, 0);
        var small = BackdropBlur.Process(pixels, width, (int)IslandGeometry.HostHeight);
        var (w, h) = BackdropBlur.OutputSize(width, (int)IslandGeometry.HostHeight);
        return BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, small, w * 4);
    }

    private static BitmapSource DrawWallpaper()
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var sky = new LinearGradientBrush(
                Color.FromRgb(0x8F, 0xB4, 0xF4), Color.FromRgb(0x14, 0x1B, 0x55), new Point(0, 0), new Point(1, 1));
            context.DrawRectangle(sky, null, new Rect(0, 0, Width, Height));
            Wave(context, "M0,420 C300,150 520,640 820,330 S1250,120 1440,260 V560 C1100,420 900,820 560,640 S150,600 0,760 Z", "#804F7BFF");
            Wave(context, "M0,820 C280,620 560,980 900,720 S1300,620 1440,700 V1180 H0 Z", "#90213AB8");
            Wave(context, "M760,0 C940,260 1180,120 1440,420 V0 Z", "#70E3ECFF");
            Wave(context, "M0,120 C220,40 360,300 620,180 S900,0 1040,0 H0 Z", "#50FFFFFF");
        }

        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    private static void Wave(DrawingContext context, string path, string colour) => context.DrawGeometry(
        new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour)), null, Geometry.Parse(path));
}
