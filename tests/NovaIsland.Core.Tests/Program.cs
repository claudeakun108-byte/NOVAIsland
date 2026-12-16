using NovaIsland.Core.Island;
using NovaIsland.Core.Logging;
using NovaIsland.Core.Music;
using NovaIsland.Core.Mvvm;
using NovaIsland.Core.Prayer;
using NovaIsland.Core.Rendering;
using NovaIsland.Core.Settings;
using NovaIsland.Core.Status;
using NovaIsland.Core.Theming;

var failures = 0;
var total = 0;

void Test(string name, Action body)
{
    total++;
    try
    {
        body();
        Console.WriteLine($"PASS  {name}");
    }
    catch (Exception e)
    {
        failures++;
        Console.WriteLine($"FAIL  {name}: {e.Message}");
    }
}

void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new InvalidOperationException($"expected {expected}, got {actual}");
    }
}

void True(bool condition, string what)
{
    if (!condition)
    {
        throw new InvalidOperationException(what);
    }
}

Test("open twice notifies once", () =>
{
    var vm = new IslandViewModel();
    var changes = 0;
    vm.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(vm.State) ? 1 : 0;
    vm.OpenCommand.Execute(null);
    vm.OpenCommand.Execute(null);
    True(vm.IsExpanded, "should be expanded");
    Equal(1, changes);
});

Test("navigation and back go to the expected panels", () =>
{
    var vm = new IslandViewModel();
    vm.ShowLyricsCommand.Execute(null);
    vm.BackCommand.Execute(null);
    Equal(IslandState.Music, vm.State);
    vm.BackCommand.Execute(null);
    Equal(IslandState.Home, vm.State);
    vm.CollapseCommand.Execute(null);
    True(!vm.IsExpanded, "collapsed");
});

Test("clock formats time, Indonesian date and greeting", () =>
{
    var vm = new IslandViewModel();
    vm.UpdateClock(new DateTime(2026, 12, 14, 17, 5, 0));
    Equal("17:05", vm.Time);
    Equal("Sen, 14 Des", vm.Date);
    Equal("Selamat sore", vm.Greeting);
});

Test("clock timer waits until the minute boundary", () =>
    Equal(TimeSpan.FromSeconds(15), IslandViewModel.UntilNextMinute(new DateTime(2026, 1, 1, 10, 0, 45))));

Test("plugging in notifies once, the first reading does not", () =>
{
    var vm = new IslandViewModel();
    vm.ApplyPower(50, false);
    Equal(IslandState.Compact, vm.State);
    vm.ApplyPower(50, true);
    Equal(IslandState.Notification, vm.State);
    True(!vm.IsExpanded, "a notice is not an open panel");
    vm.DismissNotice();
    vm.ApplyPower(51, true);
    Equal(IslandState.Compact, vm.State);
});

Test("notices respect the setting and never replace an open panel", () =>
{
    var vm = new IslandViewModel(new AppSettings { Notifications = false });
    vm.ApplyNetwork(false);
    Equal(IslandState.Compact, vm.State);
    vm.Settings.Notifications = true;
    vm.OpenCommand.Execute(null);
    vm.ApplyNetwork(true);
    Equal(IslandState.Home, vm.State);
});

Test("battery text and level handle missing values", () =>
{
    var status = new StatusViewModel();
    status.UpdatePower(80, false);
    Equal("80%", status.BatteryText);
    status.UpdatePower(null, true);
    Equal("AC", status.BatteryText);
    Equal(1.0, status.BatteryLevel);
});

Test("CPU usage and history", () =>
{
    Equal(50.0, CpuUsage.Percent(50, 60, 40));
    Equal(0.0, CpuUsage.Percent(0, 0, 0));
    var status = new StatusViewModel();
    for (var i = 0; i < 60; i++)
    {
        status.AddCpuSample(i);
    }

    Equal(40, status.CpuHistory.Count);
    Equal("CPU 59%", status.CpuText);
});

Test("lyric index follows the position", () =>
{
    LyricLine[] lines = [new(TimeSpan.FromSeconds(2), "a"), new(TimeSpan.FromSeconds(5), "b")];
    Equal(-1, LyricsTimeline.IndexAt(lines, TimeSpan.FromSeconds(1)));
    Equal(0, LyricsTimeline.IndexAt(lines, TimeSpan.FromSeconds(2)));
    Equal(1, LyricsTimeline.IndexAt(lines, TimeSpan.FromSeconds(99)));
});

Test("music does nothing without the explicit preview", () =>
{
    var music = new MusicViewModel();
    music.PlayPauseCommand.Execute(null);
    True(!music.IsPlaying && !music.IsPreview, "no fake playback");
});

Test("music preview plays, pauses, changes track and loops", () =>
{
    var music = new MusicViewModel();
    music.StartPreviewCommand.Execute(null);
    music.Advance(TimeSpan.FromSeconds(7));
    Equal(1, music.CurrentIndex);
    Equal(1, music.Rows.Count(r => r.IsCurrent));
    music.PlayPauseCommand.Execute(null);
    music.Advance(TimeSpan.FromSeconds(7));
    Equal("0:07", music.PositionText);
    music.PreviousCommand.Execute(null);
    Equal(MusicViewModel.TrackCount - 1, music.TrackIndex);
    Equal("0:00", music.PositionText);
    music.NextCommand.Execute(null);
    music.PlayPauseCommand.Execute(null);
    music.Advance(TimeSpan.FromSeconds(40));
    Equal("0:04", music.PositionText);
});

Test("next prayer wraps to tomorrow", () =>
{
    PrayerTime[] day = [new("Subuh", new TimeOnly(4, 30)), new("Isya", new TimeOnly(19, 30))];
    var (prayer, remaining) = PrayerSchedule.Next(day, new DateTime(2026, 12, 31, 23, 30, 0));
    Equal("Subuh", prayer.Name);
    Equal(TimeSpan.FromHours(5), remaining);
});

Test("prayer countdown marks the next row", () =>
{
    var prayer = new PrayerViewModel();
    prayer.Update(new DateTime(2026, 12, 14, 17, 30, 0));
    Equal("Magrib", prayer.NextName);
    Equal("00:30:00", prayer.Countdown);
    Equal("Magrib", prayer.Rows.Single(r => r.IsNext).Name);
});

Test("settings survive a round trip, reset and damage", () =>
{
    var directory = Directory.CreateTempSubdirectory("nova-test-");
    try
    {
        var path = Path.Combine(directory.FullName, "settings.json");
        var store = new SettingsStore(path);
        var settings = new AppSettings
        {
            Source = BackgroundSource.Image, ImagePath = "C:/x/y.png", Preset = "Rose", Position = IslandPosition.Right,
        };
        True(store.Save(settings), "saved");
        var loaded = store.Load();
        Equal("Rose", loaded.Preset);
        Equal(BackgroundSource.Image, loaded.Source);
        Equal("C:/x/y.png", loaded.ImagePath);
        Equal(IslandPosition.Right, loaded.Position);
        var changes = 0;
        loaded.PropertyChanged += (_, _) => changes++;
        loaded.Reset();
        Equal(BackgroundSource.Wallpaper, loaded.Source);
        True(changes >= 4, "reset announces changes");
        File.WriteAllText(path, "{ not json");
        Equal("Aurora", store.Load().Preset);
    }
    finally
    {
        directory.Delete(recursive: true);
    }
});

Test("out of range settings are clamped", () =>
{
    var settings = new AppSettings { Transparency = 9, CompactScale = 0, ExpandedWidth = 5000, Source = (BackgroundSource)42 };
    Equal(1.0, settings.Transparency);
    Equal(0.85, settings.CompactScale);
    Equal(700.0, settings.ExpandedWidth);
    Equal(BackgroundSource.Wallpaper, settings.Source);
});

Test("colour conversion round trips and rejects bad text", () =>
{
    foreach (var preset in ThemeBuilder.Presets)
    {
        var (h, sat, l) = preset.Accent.ToHsl();
        var back = Rgb.FromHsl(h, sat, l);
        True(Math.Abs(back.R - preset.Accent.R) <= 1 && Math.Abs(back.B - preset.Accent.B) <= 1, preset.Name);
    }

    Equal(new Rgb(1, 2, 3), Rgb.Parse("nonsense", new Rgb(1, 2, 3)));
    Equal("#0A0B0C", Rgb.Parse("#0a0b0c", default).Hex);
});

Test("white text stays readable on the glass over any backdrop", () =>
{
    foreach (var preset in ThemeBuilder.Presets)
    {
        foreach (var luminance in new[] { 0.0, 0.2, 0.5, 0.8, 1.0 })
        {
            foreach (var transparency in new[] { 0.0, 0.5, 1.0 })
            {
                var theme = ThemeBuilder.Build(preset.Accent, preset.Tint, transparency, 0, luminance, 0.5, 0.5, 0.5);
                var grey = (byte)Math.Round(Math.Pow(luminance, 1 / 2.2) * 255);
                var total = 1 - ((1 - theme.Scrim) * (1 - theme.BodyOpacity));
                var mixed = new Rgb(
                    (byte)((grey * (1 - total)) + (theme.TintBottom.R * total)),
                    (byte)((grey * (1 - total)) + (theme.TintBottom.G * total)),
                    (byte)((grey * (1 - total)) + (theme.TintBottom.B * total)));
                True(mixed.ContrastWith(ThemeBuilder.White) >= 4.0, $"{preset.Name} L{luminance} T{transparency}");
            }
        }
    }
});

Test("a bright backdrop gets more scrim than a dark one, and overlay only adds", () =>
{
    var tint = ThemeBuilder.Find("Aurora").Tint;
    var dark = ThemeBuilder.Build(tint, tint, 0.5, 0, 0.05, 0.5, 0.5, 0.5).Scrim;
    var bright = ThemeBuilder.Build(tint, tint, 0.5, 0, 0.9, 0.5, 0.5, 0.5).Scrim;
    var more = ThemeBuilder.Build(tint, tint, 0.5, 1, 0.05, 0.5, 0.5, 0.5).Scrim;
    True(bright > dark, $"{bright} vs {dark}");
    True(more >= dark && more >= 0.59, $"overlay {more}");
});

Test("brightness reads the lit part of an image", () =>
{
    var dark = Enumerable.Repeat(unchecked((int)0xFF101010), 1000).ToArray();
    var mixed = Enumerable.Repeat(unchecked((int)0xFF101010), 700).Concat(Enumerable.Repeat(unchecked((int)0xFFF0F0F0), 300)).ToArray();
    True(PaletteExtractor.Brightness(dark) < 0.02, "dark");
    True(PaletteExtractor.Brightness(mixed) > 0.7, "bright patch counts");
});

Test("palette finds the dominant colour and ignores grey", () =>
{
    var orange = unchecked((int)0xFFE07020);
    var image = Enumerable.Repeat(unchecked((int)0xFF808080), 700).Concat(Enumerable.Repeat(orange, 300)).ToArray();
    var found = PaletteExtractor.Dominant(image);
    True(found is { } c && c.ToHsl().Hue is > 15 and < 40, $"got {found?.Hex}");
    True(PaletteExtractor.Dominant(Enumerable.Repeat(unchecked((int)0xFF808080), 100).ToArray()) is null, "grey");
});

Test("each background source picks its own colours", () =>
{
    var settings = new AppSettings { Source = BackgroundSource.Wallpaper };
    var green = settings.ResolveTheme(new BackdropInfo(new Rgb(30, 200, 90), 0.3)).Accent.ToHsl().Hue;
    True(green is > 100 and < 170, $"wallpaper {green}");
    settings.Source = BackgroundSource.Preset;
    settings.Preset = "Sunset";
    True(settings.ResolveTheme(BackdropInfo.Unknown).Accent.ToHsl().Hue < 40, "preset");
    settings.Source = BackgroundSource.Color;
    settings.BackgroundColor = "#2040E0";
    var blue = settings.ResolveTheme(BackdropInfo.Unknown).Accent.ToHsl().Hue;
    True(blue is > 210 and < 250, $"colour {blue}");
    settings.AccentColor = "#FF00FF";
    True(Math.Abs(settings.ResolveTheme(BackdropInfo.Unknown).Accent.ToHsl().Hue - 300) < 5, "accent override");
});

Test("wallpaper sampling follows the screen position", () =>
{
    // Left half red, right half blue, on a monitor with the same shape.
    var image = Enumerable.Range(0, 200 * 100)
        .Select(i => (i % 200) < 100 ? unchecked((int)0xFFFF0000) : unchecked((int)0xFF0000FF)).ToArray();
    var left = BackdropBlur.FromWallpaper(image, 200, 100, 2000, 1000, 100, 0, 400, 100, 8, 2, 0);
    var right = BackdropBlur.FromWallpaper(image, 200, 100, 2000, 1000, 1500, 0, 400, 100, 8, 2, 0);
    True(left.All(p => p == unchecked((int)0xFFFF0000)), "left");
    True(right.All(p => p == unchecked((int)0xFF0000FF)), "right");
});

Test("activity changes the compact pill", () =>
{
    var vm = new IslandViewModel();
    var idle = vm.Shape.Width;
    var raised = 0;
    vm.PropertyChanged += (_, e) => raised += e.PropertyName == nameof(vm.Activity) ? 1 : 0;
    vm.Prayer.StartPreviewCommand.Execute(null);
    Equal(CompactActivity.Prayer, vm.Activity);
    vm.Music.StartPreviewCommand.Execute(null);
    Equal(CompactActivity.Music, vm.Activity);
    Equal(2, raised);
    True(vm.Shape.Width > idle, "wider");
});

Test("backdrop blur keeps a flat colour and shrinks the image", () =>
{
    var source = Enumerable.Repeat(unchecked((int)0xFF808080), 64 * 32).ToArray();
    var result = BackdropBlur.Process(source, 64, 32);
    Equal(8 * 4, result.Length);
    True(result.All(p => p == unchecked((int)0xFF808080)), "colour changed");
});

Test("host window fits every shape at the largest sizes with overshoot", () =>
{
    var shapes = Enum.GetValues<IslandState>()
        .SelectMany(st => Enum.GetValues<CompactActivity>().Select(a => IslandGeometry.For(st, a, 1.3, 680)))
        .ToArray();
    foreach (var from in shapes)
    {
        foreach (var to in shapes)
        {
            var peak = IslandGeometry.Lerp(from, to, 1.08);
            True(peak.Width + 24 <= IslandGeometry.HostWidth, $"width {peak.Width}");
            True(peak.Height + 24 <= IslandGeometry.HostHeight, $"height {peak.Height}");
        }
    }
});

Test("spring starts at 0, ends at 1 and bounce controls overshoot", () =>
{
    double Peak(double bounce) => Enumerable.Range(0, 1001).Max(i => Spring.Evaluate(i / 1000.0, bounce));
    Equal(0.0, Spring.Evaluate(0));
    Equal(1.0, Spring.Evaluate(1));
    True(Peak(0) < 1.002, "calm");
    True(Peak(1) is > 1.03 and < 1.1, $"lively {Peak(1)}");
    True(Math.Abs(Spring.Evaluate(0.999) - 1) < 0.005, "jump at the end");
});

Test("placement centres at 100% scaling", () =>
    Equal(new PixelRect(750, 0, 420, 284), Placement.Top(new PixelRect(0, 0, 1920, 1040), 420, 284, 96)));

Test("placement scales on a monitor left of the primary", () =>
    Equal(new PixelRect(-1275, 40, 630, 426), Placement.Top(new PixelRect(-1920, 40, 1920, 1040), 420, 284, 144)));

Test("integrated position attaches to the edge and offsets move it", () =>
{
    Equal(0.0, Placement.TopInset(IslandPosition.Integrated, 0));
    Equal(20.0, Placement.TopInset(IslandPosition.Integrated, 20));
    Equal(8.0, Placement.TopInset(IslandPosition.Center, 0));
    Equal(32.0, Placement.TopInset(IslandPosition.Right, 24));
    True(Placement.IsAttached(IslandPosition.Integrated, 0), "attached");
    True(!Placement.IsAttached(IslandPosition.Integrated, 12), "floating once raised");
    True(!Placement.IsAttached(IslandPosition.Center, 0), "centre floats");
});

Test("custom offset scales with DPI and stays on the monitor", () =>
{
    var area = new PixelRect(0, 0, 1920, 1040);
    Equal(960 - 380 + 200, Placement.Top(area, 760, 548, 96, IslandPosition.Custom, 200).Left);
    var scaled = Placement.Top(new PixelRect(0, 0, 2880, 1560), 760, 548, 144, IslandPosition.Custom, 200);
    Equal(1440 - 570 + 300, scaled.Left);
    Equal(0, Placement.Top(area, 760, 548, 96, IslandPosition.Custom, -400 - 5000).Left);
    Equal(1920 - 760, Placement.Top(area, 760, 548, 96, IslandPosition.Custom, 5000).Left);
});

Test("a monitor smaller than the host window still gets a window inside it", () =>
{
    var tiny = new PixelRect(-700, 0, 700, 400);
    var bounds = Placement.Top(tiny, 760, 548, 96);
    True(bounds.Left >= -700 && bounds.Left + bounds.Width <= 0 && bounds.Height <= 400, $"{bounds}");
});

Test("offsets and positions are clamped and saved", () =>
{
    var settings = new AppSettings { VerticalOffset = 500, HorizontalOffset = -9999, Position = (IslandPosition)99 };
    Equal(48.0, settings.VerticalOffset);
    Equal(-400.0, settings.HorizontalOffset);
    Equal(IslandPosition.Integrated, settings.Position);
    Equal(IslandPosition.Integrated, new AppSettings().Position);
});

Test("placement follows the chosen side", () =>
{
    var area = new PixelRect(0, 0, 1920, 1040);
    Equal(0, Placement.Top(area, 760, 490, 96, IslandPosition.Left).Left);
    Equal(1160, Placement.Top(area, 760, 490, 96, IslandPosition.Right).Left);
});

Test("monitor cycling wraps and tolerates zero monitors", () =>
{
    Equal(0, Placement.NextIndex(1, 2));
    Equal(0, Placement.NextIndex(0, 0));
});

Test("disabled command does not execute", () =>
{
    var ran = false;
    new RelayCommand(() => ran = true, () => false).Execute(null);
    True(!ran, "ran");
});

Test("logger appends and rotates", () =>
{
    var directory = Directory.CreateTempSubdirectory("nova-test-");
    try
    {
        var path = Path.Combine(directory.FullName, "logs", "nova.log");
        var log = new FileLogger(path, maxBytes: 10);
        log.Info("first");
        log.Error("second", new InvalidOperationException("boom"));
        True(File.ReadAllText(path + ".old").Contains("first"), "old file");
        True(File.ReadAllText(path).Contains("boom"), "new file");
    }
    finally
    {
        directory.Delete(recursive: true);
    }
});

Console.WriteLine($"{total - failures}/{total} passed");
return failures == 0 ? 0 : 1;
