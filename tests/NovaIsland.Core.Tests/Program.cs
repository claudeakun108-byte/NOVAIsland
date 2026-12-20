using NovaIsland.Core.Island;
using NovaIsland.Core.Logging;
using NovaIsland.Core.Music;
using NovaIsland.Core.Mvvm;
using NovaIsland.Core.Performance;
using NovaIsland.Core.Visibility;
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
    // Colour is toned down, so compare which channel dominates rather than the exact value.
    True(left.All(p => ((p >> 16) & 255) > (p & 255) + 40), "left");
    True(right.All(p => (p & 255) > ((p >> 16) & 255) + 40), "right");
});

Test("activity changes the compact pill", () =>
{
    var vm = new IslandViewModel(new AppSettings { MinimalLyricsIdle = false });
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

Test("backdrop blur tones a vivid colour down instead of boosting it", () =>
{
    var green = unchecked((int)0xFF28B45A);
    var result = BackdropBlur.Process(Enumerable.Repeat(green, 64 * 32).ToArray(), 64, 32)[0];
    int Spread(int p) { int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255; return Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)); }
    True(Spread(result) < Spread(green), "less colourful than the source");
    True(Spread(result) > 0, "still tinted, so the background is felt");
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

// ---- Stage 1B: media session, lyrics ----

MediaSnapshot Snap(string title = "Lagu A", string artist = "Artis A", MediaStatus status = MediaStatus.Playing,
    MediaKind kind = MediaKind.Music, double position = 0, double duration = 200, string app = "Pemutar",
    bool next = true, bool previous = true, bool seek = true, double rate = 1) =>
    new(app, title, artist, "Album", status, kind, TimeSpan.FromSeconds(position), TimeSpan.FromSeconds(duration),
        rate, true, next, previous, seek);

LyricsResult Found(string lrc, string source = "tes") =>
    new(LyricsStatus.Found, LrcParser.Parse(lrc), source);

const string Song = "[00:05.00]satu\n[00:10.00]dua\n[00:15.50]tiga\n";

void WaitFor(Task task) => task.GetAwaiter().GetResult();

Test("media session: a music session is detected with title, artist and app", () =>
{
    var music = new MusicViewModel();
    music.ApplyMedia(Snap(position: 12));
    True(music.IsLive && music.HasMedia && !music.IsPreview, "live");
    Equal("Lagu A", music.Title);
    Equal("Artis A", music.Artist);
    Equal("Pemutar", music.AppName);
    Equal("0:12", music.PositionText);
    Equal("3:20", music.DurationText);
    True(music.IsPlaying, "playing");
});

Test("media session: player names are readable", () =>
{
    Equal("Spotify", MediaNames.App("Spotify.exe"));
    Equal("ZuneMusic", MediaNames.App("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic"));
    Equal("chrome", MediaNames.App("chrome.exe"));
    Equal("Pemutar media", MediaNames.App(null));
});

Test("media session: no session, stopped session and video are idle", () =>
{
    var music = new MusicViewModel();
    music.ApplyMedia(null);
    True(!music.HasMedia, "nothing");
    music.ApplyMedia(Snap(status: MediaStatus.Stopped));
    True(!music.HasMedia, "stopped");
    music.ApplyMedia(Snap(kind: MediaKind.Video));
    True(!music.HasMedia, "video is not music");
    music.ApplyMedia(Snap(kind: MediaKind.Image));
    True(!music.HasMedia, "image is not music");
    music.ApplyMedia(Snap(kind: MediaKind.Unknown));
    True(music.IsLive, "a session that does not say what it plays is shown");
});

Test("media session: paused is shown, and ending the session returns to idle", () =>
{
    var vm = new IslandViewModel(new AppSettings { MinimalLyricsIdle = false });
    vm.Music.ApplyMedia(Snap(status: MediaStatus.Paused));
    True(vm.Music.HasMedia && !vm.Music.IsPlaying, "paused");
    Equal(CompactActivity.Music, vm.Activity);
    vm.Music.ApplyMedia(Snap(status: MediaStatus.Stopped));
    Equal(CompactActivity.Idle, vm.Activity);
    vm.Music.ApplyMedia(Snap());
    vm.Music.ApplyMedia(null);
    Equal(CompactActivity.Idle, vm.Activity);
    Equal(LyricsStatus.None, vm.Music.LyricsStatus);
});

Test("media session: empty metadata is handled", () =>
{
    var music = new MusicViewModel();
    var asked = 0;
    music.TrackChanged += _ => asked++;
    music.ApplyMedia(Snap(title: "  ", artist: ""));
    Equal("Media tanpa judul", music.Title);
    Equal("Pemutar", music.Artist);
    Equal(0, asked);
    Equal(LyricsStatus.Unavailable, music.LyricsStatus);
    True(music.Artwork is null, "no artwork");
});

Test("media session: a new song resets position and lyrics, the same song does not", () =>
{
    var music = new MusicViewModel();
    var tracks = new List<TrackInfo>();
    music.TrackChanged += tracks.Add;
    music.ApplyMedia(Snap(position: 30));
    music.SetLyrics(tracks[0].Key, Found(Song));
    True(music.HasLyrics, "lyrics A");
    music.ApplyMedia(Snap(position: 33));
    Equal(1, tracks.Count);
    True(music.HasLyrics, "kept for the same song");
    music.ApplyMedia(Snap(title: "Lagu B", artist: "Artis B", position: 1));
    Equal(2, tracks.Count);
    Equal("Lagu B", music.Title);
    Equal("0:01", music.PositionText);
    True(!music.HasLyrics, "lyrics A are gone");
    Equal(LyricsStatus.Searching, music.LyricsStatus);
    music.SetLyrics(tracks[0].Key, Found(Song));
    True(!music.HasLyrics, "a late answer for song A is ignored");
});

Test("media session: artwork is kept only while the song is shown", () =>
{
    var music = new MusicViewModel();
    music.ApplyMedia(Snap());
    music.SetArtwork("picture");
    Equal("picture", (string?)music.Artwork);
    music.ApplyMedia(null);
    True(music.Artwork is null, "cleared");
});

Test("media session: a live song replaces the preview and the preview cannot mix in", () =>
{
    var music = new MusicViewModel();
    music.StartPreviewCommand.Execute(null);
    True(music.IsPreview, "preview");
    music.ApplyMedia(Snap());
    True(music.IsLive && !music.IsPreview, "live took over");
    Equal("Lagu A", music.Title);
    music.StartPreviewCommand.Execute(null);
    True(!music.IsPreview, "no sample data beside a real song");
});

Test("media session: position follows the clock, the rate, and stops at the end or when paused", () =>
{
    var music = new MusicViewModel();
    music.ApplyMedia(Snap(position: 10, duration: 20));
    music.Advance(TimeSpan.FromSeconds(4));
    Equal("0:14", music.PositionText);
    music.ApplyMedia(Snap(position: 10, duration: 20, rate: 2));
    music.Advance(TimeSpan.FromSeconds(4));
    Equal("0:18", music.PositionText);
    music.Advance(TimeSpan.FromSeconds(30));
    Equal("0:20", music.PositionText);
    music.ApplyMedia(Snap(position: 5, duration: 20, status: MediaStatus.Paused));
    music.Advance(TimeSpan.FromSeconds(4));
    Equal("0:05", music.PositionText);
});

Test("media controls reach the session; unsupported ones are disabled", () =>
{
    var music = new MusicViewModel();
    var controller = new FakeController();
    music.AttachController(controller);
    music.ApplyMedia(Snap(next: false));
    True(music.PlayPauseCommand.CanExecute(null), "toggle");
    True(!music.NextCommand.CanExecute(null), "next unsupported");
    music.PlayPauseCommand.Execute(null);
    music.PreviousCommand.Execute(null);
    music.NextCommand.Execute(null);
    var wait = DateTime.UtcNow.AddSeconds(3);
    while (controller.Calls.Count < 2 && DateTime.UtcNow < wait)
    {
        Thread.Sleep(10);
    }

    Equal("previous,toggle", string.Join(',', controller.Calls.Order()));
});

Test("media controls: seeking only follows a real jump and needs a seekable session", () =>
{
    var music = new MusicViewModel();
    var controller = new FakeController();
    music.AttachController(controller);
    music.ApplyMedia(Snap(position: 50));
    music.PositionSeconds = 50.4;     // the slider echoing the timer
    music.PositionSeconds = 120;      // the user dragged
    var wait = DateTime.UtcNow.AddSeconds(3);
    while (controller.Calls.Count < 1 && DateTime.UtcNow < wait)
    {
        Thread.Sleep(10);
    }

    Equal("seek 120", string.Join(',', controller.Calls));
    Equal("2:00", music.PositionText);
    music.ApplyMedia(Snap(position: 50, seek: false));
    music.PositionSeconds = 150;
    Thread.Sleep(100);
    Equal(1, controller.Calls.Count);
    Equal("0:50", music.PositionText);
});

Test("LRC: stamps, several stamps per line, fractions of any length, tags and word stamps", () =>
{
    var doc = LrcParser.Parse("\uFEFF[ti:Judul]\n[ar:Artis]\n[00:01.5]a\n[00:02]b\n[00:03.123][00:09.5]c <00:03.50>d\n[length: 3:00]\n");
    True(doc.IsSynced, "synced");
    Equal("Judul", doc.Title);
    Equal("Artis", doc.Artist);
    Equal(4, doc.Lines.Count);
    Equal(1.5, doc.Lines[0].Start.TotalSeconds);
    Equal(3.123, doc.Lines[2].Start.TotalSeconds);
    Equal("c d", doc.Lines[2].Text);
    Equal(9.5, doc.Lines[3].Start.TotalSeconds);
});

Test("LRC: offset, out-of-order stamps and empty lines", () =>
{
    var doc = LrcParser.Parse("[offset:+500]\n[00:20.00]akhir\n[00:05.00]awal\n[00:10.00]\n[00:00.20]sangat awal\n");
    Equal("sangat awal", doc.Lines[0].Text);
    Equal(0.0, doc.Lines[0].Start.TotalSeconds);
    Equal("awal", doc.Lines[1].Text);
    Equal(4.5, doc.Lines[1].Start.TotalSeconds);
    Equal("", doc.Lines[2].Text);
    Equal("akhir", doc.Lines[3].Text);
    True(doc.Lines.Zip(doc.Lines.Skip(1)).All(p => p.First.Start <= p.Second.Start), "ordered");
});

Test("LRC: empty, garbage and unsynchronised text never throw", () =>
{
    True(LrcParser.Parse(null).Lines.Count == 0, "null");
    True(LrcParser.Parse("").Lines.Count == 0, "empty");
    True(LrcParser.Parse("[xx:yy]nonsense\n[99999:00]x\n\u0000\u0001").Lines.Count == 0, "garbage");
    var plain = LrcParser.Parse("baris satu\nbaris dua");
    True(!plain.IsSynced && plain.Lines.Count == 0, "no stamps means not synchronised");
    Equal(LrcParser.MaxLines, LrcParser.Parse(string.Concat(Enumerable.Range(0, 5000).Select(i => $"[{i / 60:00}:{i % 60:00}.00]x\n"))).Lines.Count);
});

Test("lyrics sync: the current and next line follow the position, and a seek back follows too", () =>
{
    var music = new MusicViewModel();
    var tracks = new List<TrackInfo>();
    music.TrackChanged += tracks.Add;
    music.ApplyMedia(Snap(position: 0));
    music.SetLyrics(tracks[0].Key, Found(Song));
    Equal(-1, music.CurrentIndex);
    Equal("", music.CurrentLine);
    Equal("satu", music.NextLine == "" ? "" : "satu");
    music.Advance(TimeSpan.FromSeconds(5.2));
    Equal("satu", music.CurrentLine);
    Equal("dua", music.NextLine);
    music.Advance(TimeSpan.FromSeconds(5));
    Equal("dua", music.CurrentLine);
    music.Advance(TimeSpan.FromSeconds(20));
    Equal("tiga", music.CurrentLine);
    Equal("", music.NextLine);
    music.ApplyMedia(Snap(position: 6));
    Equal("satu", music.CurrentLine);
    Equal(1, music.Rows.Count(r => r.IsCurrent));
});

Test("lyrics: unsynchronised or empty results become unavailable with the reason", () =>
{
    var music = new MusicViewModel();
    var tracks = new List<TrackInfo>();
    music.TrackChanged += tracks.Add;
    music.ApplyMedia(Snap());
    music.SetLyrics(tracks[0].Key, LyricsResult.Missing("src", "File LRC kosong"));
    True(music.LyricsUnavailable && !music.HasLyrics, "unavailable");
    Equal("File LRC kosong", music.LyricsMessage);
    music.SetLyrics(tracks[0].Key, new LyricsResult(LyricsStatus.Found, LrcParser.Parse("tanpa waktu"), "src"));
    True(music.LyricsUnavailable && !music.HasLyrics, "unsynchronised is not shown as synchronised lyrics");
});

string Temp(out DirectoryInfo directory)
{
    directory = Directory.CreateTempSubdirectory("nova-lrc-");
    return directory.FullName;
}

Test("local lyrics: a folder is matched by name, indexed once, and a missing song is remembered", () =>
{
    var folder = Temp(out var directory);
    try
    {
        File.WriteAllText(Path.Combine(folder, "Artis A - Lagu A.lrc"), Song);
        File.WriteAllText(Path.Combine(folder, "Cuma Judul.lrc"), Song);
        File.WriteAllText(Path.Combine(folder, "Rusak - Lagu.lrc"), "bukan lrc sama sekali");
        File.WriteAllText(Path.Combine(folder, "Kosong - Lagu.lrc"), "");
        var local = new LocalLrcProvider(() => folder, _ => null);
        var service = new LyricsService([local]);
        var a = WaitTask(service.GetAsync(new("Lagu A", "Artis A", "", TimeSpan.Zero)));
        Equal(LyricsStatus.Found, a.Status);
        Equal("Artis A - Lagu A.lrc", a.Source);
        Equal(LyricsStatus.Found, WaitTask(service.GetAsync(new("cuma judul", "siapa saja", "", TimeSpan.Zero))).Status);
        var bad = WaitTask(service.GetAsync(new("Lagu", "Rusak", "", TimeSpan.Zero)));
        Equal(LyricsStatus.Unavailable, bad.Status);
        True(bad.Message!.Contains("timestamp"), "reason for text without stamps");
        True(WaitTask(service.GetAsync(new("Lagu", "Kosong", "", TimeSpan.Zero))).Status == LyricsStatus.Unavailable, "empty file");
        var none = WaitTask(service.GetAsync(new("Tidak Ada", "Siapa", "", TimeSpan.Zero)));
        Equal(LyricsStatus.Unavailable, none.Status);
        var lookups = service.Lookups;
        WaitTask(service.GetAsync(new("Tidak Ada", "Siapa", "", TimeSpan.Zero)));
        WaitTask(service.GetAsync(new("Lagu A", "Artis A", "", TimeSpan.Zero)));
        Equal(lookups, service.Lookups);
        Equal(1, local.Scans);
        WaitTask(service.GetAsync(new("Tidak Ada", "Siapa", "", TimeSpan.Zero), refresh: true));
        Equal(lookups + 1, service.Lookups);
    }
    finally
    {
        directory.Delete(recursive: true);
    }
});

T WaitTask<T>(Task<T> task) => task.GetAwaiter().GetResult();

Test("local lyrics: a chosen file wins, a missing chosen file is reported, no folder means no lyrics", () =>
{
    var folder = Temp(out var directory);
    try
    {
        var file = Path.Combine(folder, "pilihan.lrc");
        File.WriteAllText(file, Song);
        var map = new Dictionary<string, string> { [TrackInfo.KeyOf("Artis A", "Lagu A")] = file };
        var local = new LocalLrcProvider(() => null, key => map.GetValueOrDefault(key));
        Equal(LyricsStatus.Found, WaitTask(new LyricsService([local]).GetAsync(new("Lagu A", "Artis A", "", TimeSpan.Zero))).Status);
        File.Delete(file);
        var gone = WaitTask(new LyricsService([local]).GetAsync(new("Lagu A", "Artis A", "", TimeSpan.Zero)));
        Equal(LyricsStatus.Unavailable, gone.Status);
        True(gone.Message!.Contains("tidak ditemukan"), "message");
        var nothing = WaitTask(new LyricsService([local]).GetAsync(new("Lain", "Artis", "", TimeSpan.Zero)));
        Equal(LyricsStatus.Unavailable, nothing.Status);
    }
    finally
    {
        directory.Delete(recursive: true);
    }
});

Test("lyrics providers are tried in order and a failing one does not stop the next", () =>
{
    var failing = new FakeProvider(_ => throw new IOException("disk"));
    var empty = new FakeProvider(_ => Task.FromResult<LyricsResult?>(null));
    var good = new FakeProvider(_ => Task.FromResult<LyricsResult?>(Found(Song, "baik")));
    var result = WaitTask(new LyricsService([failing, empty, good]).GetAsync(new("x", "y", "", TimeSpan.Zero)));
    Equal(LyricsStatus.Found, result.Status);
    Equal("baik", result.Source);
    var all = WaitTask(new LyricsService([failing, empty]).GetAsync(new("x", "y", "", TimeSpan.Zero)));
    Equal(LyricsStatus.Error, all.Status);
});

Test("lyrics coordinator: lookup on song change, once per song, cancelled answers are dropped", () =>
{
    var music = new MusicViewModel();
    var gate = new TaskCompletionSource<LyricsResult?>();
    var provider = new FakeProvider(q => q.Title == "Lagu A" ? gate.Task : Task.FromResult<LyricsResult?>(Found(Song, "B")));
    var service = new LyricsService([provider]);
    using var coordinator = new LyricsCoordinator(music, service);
    music.ApplyMedia(Snap());                                   // A starts, answer pending
    Equal(LyricsStatus.Searching, music.LyricsStatus);
    music.ApplyMedia(Snap(title: "Lagu B", artist: "Artis B")); // B starts
    WaitFor(coordinator.Idle);
    Equal(LyricsStatus.Found, music.LyricsStatus);
    Equal("B", music.LyricsSource);
    gate.SetResult(Found("[00:01.00]salah", "A"));              // A's late answer
    Thread.Sleep(50);
    Equal("B", music.LyricsSource);
    music.ApplyMedia(Snap(title: "Lagu B", artist: "Artis B", position: 40));
    Equal(2, provider.Calls);
    coordinator.Refresh();
    WaitFor(coordinator.Idle);
    Equal(3, provider.Calls);
});

Test("lyrics strip: only for a playing real song with synchronised lyrics, and the setting turns it off", () =>
{
    var vm = new IslandViewModel(new AppSettings { MinimalLyricsIdle = false });
    var tracks = new List<TrackInfo>();
    vm.Music.TrackChanged += tracks.Add;
    vm.Music.ApplyMedia(Snap());
    True(!vm.ShowsLyricsStrip, "no lyrics yet");
    vm.Music.SetLyrics(tracks[0].Key, Found(Song));
    True(vm.ShowsLyricsStrip, "shown by itself");
    Equal(CompactActivity.MusicLyrics, vm.Activity);
    True(vm.Shape.Height > IslandGeometry.For(IslandState.Compact, CompactActivity.Music).Height, "grows downwards");
    vm.Music.ApplyMedia(Snap(status: MediaStatus.Paused));
    True(!vm.ShowsLyricsStrip, "hidden when paused");
    Equal(CompactActivity.Music, vm.Activity);
    vm.Music.ApplyMedia(Snap());
    True(vm.ShowsLyricsStrip, "back when playing");
    vm.Settings.ShowLyrics = false;
    True(!vm.ShowsLyricsStrip, "hidden by the setting");
    vm.Settings.ShowLyrics = true;
    vm.Music.ApplyMedia(Snap(title: "Lagu B", artist: "B"));
    True(!vm.ShowsLyricsStrip, "next song has no lyrics yet");
    vm.Music.ApplyMedia(null);
    Equal(CompactActivity.Idle, vm.Activity);
});

Test("lyrics strip: height follows font size and line count and the sample never opens it", () =>
{
    var one = LyricsLayout.StripHeight(LyricsLines.Current, 14);
    var two = LyricsLayout.StripHeight(LyricsLines.CurrentAndNext, 14);
    True(two > one && one > 0, "two lines are taller");
    True(LyricsLayout.StripHeight(LyricsLines.Current, 20) > one, "bigger font is taller");
    Equal(LyricsLayout.StripHeight(LyricsLines.Current, 20), LyricsLayout.StripHeight(LyricsLines.Current, 99));
    var vm = new IslandViewModel(new AppSettings { MinimalLyricsIdle = false });
    vm.Music.StartPreviewCommand.Execute(null);
    True(!vm.ShowsLyricsStrip, "sample data is not presented as automatic lyrics");
    var tallest = IslandGeometry.For(IslandState.Compact, CompactActivity.MusicLyrics, 1.3, 700, LyricsLayout.StripHeight(LyricsLines.CurrentAndNext, 20));
    True(tallest.Height + IslandGeometry.TopMargin + 48 < IslandGeometry.HostHeight, "fits the host window");
    True(tallest.Width < IslandGeometry.HostWidth, "fits the host width");
});

Test("lyrics settings are clamped, saved and survive a reset of the appearance", () =>
{
    var settings = new AppSettings { LyricsFontSize = 99, LyricsOpacity = 0, LyricsFolder = "D:\\lirik", LyricsLines = LyricsLines.Current };
    settings.LrcFiles = new() { ["a|b"] = "C:\\x.lrc" };
    Equal(20.0, settings.LyricsFontSize);
    Equal(0.3, settings.LyricsOpacity);
    var path = Path.Combine(Path.GetTempPath(), $"nova-settings-{Guid.NewGuid():N}.json");
    try
    {
        var store = new SettingsStore(path);
        True(store.Save(settings), "saved");
        var loaded = store.Load();
        Equal("D:\\lirik", loaded.LyricsFolder);
        Equal("C:\\x.lrc", loaded.LrcFiles["a|b"]);
        Equal(LyricsLines.Current, loaded.LyricsLines);
        loaded.ShowLyrics = false;
        loaded.Reset();
        True(loaded.ShowLyrics, "reset restores the toggle");
        Equal("D:\\lirik", loaded.LyricsFolder);
    }
    finally
    {
        File.Delete(path);
    }
});

// ---- Stage 1C: sizes, closed content, lyrics placement, restore defaults ----

Test("sizes: defaults are slim and the user's sizes resize the pill", () =>
{
    var idle = IslandGeometry.For(IslandState.Compact);
    Equal(200.0, idle.Width);
    Equal(34.0, idle.Height);
    var wide = IslandGeometry.For(IslandState.Compact, metrics: new IslandMetrics(ClosedWidth: 300, ClosedHeight: 40));
    Equal(300.0, wide.Width);
    Equal(40.0, wide.Height);
    var clamped = IslandGeometry.For(IslandState.Compact, metrics: new IslandMetrics(ClosedWidth: 5000, ClosedHeight: 1));
    Equal(320.0, clamped.Width);
    Equal(26.0, clamped.Height);
});

Test("sizes: the music pill follows the closed width and stays slim", () =>
{
    var small = IslandGeometry.For(IslandState.Compact, CompactActivity.Music);
    var large = IslandGeometry.For(IslandState.Compact, CompactActivity.Music, metrics: new IslandMetrics(ClosedWidth: 320));
    True(large.Width > small.Width, "wider");
    Equal(40.0, small.Height);
    True(small.Width is >= 260 and <= 380, "within range");
});

Test("sizes: expanded height and corner curve apply to every panel", () =>
{
    var tall = new IslandMetrics(ExpandedHeight: 300, CornerCurve: 0.5);
    var normal = IslandGeometry.For(IslandState.Music);
    var changed = IslandGeometry.For(IslandState.Music, metrics: tall);
    Equal(normal.Height + 48, changed.Height);
    True(changed.Radius < normal.Radius, "squarer corners");
    Equal(IslandGeometry.For(IslandState.Home, metrics: tall).Height + 36, changed.Height);
    var pill = IslandGeometry.For(IslandState.Compact, metrics: new IslandMetrics(CornerCurve: 0.5));
    True(pill.Radius < pill.Height / 2, "pill corners follow the curve");
});

Test("sizes: the biggest settings still fit the host window and a small screen", () =>
{
    var biggest = new IslandMetrics(320, 44, 300, 1);
    foreach (var state in Enum.GetValues<IslandState>())
    {
        foreach (var activity in Enum.GetValues<CompactActivity>())
        {
            var shape = IslandGeometry.For(state, activity, 1.3, 700, LyricsLayout.StripHeight(LyricsLines.CurrentAndNext, 20), biggest);
            True(shape.Width <= IslandGeometry.HostWidth - 30, $"{state}/{activity} width");
            True(shape.Height + 48 + IslandGeometry.TopMargin < IslandGeometry.HostHeight, $"{state}/{activity} height");
        }
    }

    // 150 % scaling on a 1366x768 laptop: the host window is clamped inside the work area.
    var area = new PixelRect(0, 0, 1366, 728);
    var rect = Placement.Top(area, IslandGeometry.HostWidth, IslandGeometry.HostHeight, 144);
    True(rect.Left >= 0 && rect.Left + rect.Width <= 1366 && rect.Top + rect.Height <= 728, "inside the screen");
});

Test("closed layout: the clock goes first when room runs out, then the visualizer, artist and artwork", () =>
{
    var all = new AppSettings();
    var roomy = ClosedLayout.Music(380, all);
    True(roomy.Artwork && roomy.Title && roomy.Artist && roomy.Clock && roomy.Visualizer, "everything fits");
    var mid = ClosedLayout.Music(290, all);
    True(!mid.Clock && mid.Visualizer && mid.Artist, "clock dropped first");
    var tight = ClosedLayout.Music(230, all);
    True(!tight.Clock && !tight.Visualizer, "visualizer dropped next");
    var tiny = ClosedLayout.Music(150, all);
    True(!tiny.Artist && !tiny.Artwork && tiny.Title, "title always stays");
});

Test("closed layout: the user's choices are respected", () =>
{
    var settings = new AppSettings { ShowArtwork = false, ShowArtist = false, ShowClock = false, ShowVisualizer = false };
    var content = ClosedLayout.Music(380, settings);
    True(!content.Artwork && !content.Artist && !content.Clock && !content.Visualizer && content.Title, "off stays off");
    settings.ShowTitle = false;
    True(ClosedLayout.Music(380, settings).Title, "a pill with no title and no artist still names the song");
    settings.ShowArtist = true;
    var artistOnly = ClosedLayout.Music(380, settings);
    True(!artistOnly.Title && artistOnly.Artist, "artist only");
    True(!ClosedLayout.IdleClock(200, new AppSettings { ShowClock = false, IdleStyle = IdleStyle.Clock }), "idle clock off");
    True(ClosedLayout.IdleClock(200, new AppSettings { IdleStyle = IdleStyle.Clock }), "idle clock on");
});

Test("lyrics placement: inside, below and panel behave differently and pausing closes them", () =>
{
    var vm = new IslandViewModel(new AppSettings { MinimalLyricsIdle = false });
    var tracks = new List<TrackInfo>();
    vm.Music.TrackChanged += tracks.Add;
    vm.Music.ApplyMedia(Snap());
    vm.Music.SetLyrics(tracks[0].Key, Found(Song));
    vm.Settings.LyricsPlacement = LyricsPlacement.Below;
    True(vm.ShowsLyricsStrip && !vm.LyricsInside, "below");
    Equal(CompactActivity.MusicLyrics, vm.Activity);
    vm.Settings.LyricsPlacement = LyricsPlacement.Inside;
    True(!vm.ShowsLyricsStrip && vm.LyricsInside, "inside");
    Equal(CompactActivity.Music, vm.Activity);
    var insideHeight = vm.Shape.Height;
    Equal(IslandGeometry.For(IslandState.Compact, CompactActivity.Music).Height, insideHeight);
    vm.Settings.LyricsPlacement = LyricsPlacement.Panel;
    True(!vm.ShowsLyricsStrip && !vm.LyricsInside, "panel: nothing in the closed pill");
    True(vm.Music.HasLyrics, "lyrics are still loaded for the panel");
    vm.Settings.LyricsPlacement = LyricsPlacement.Inside;
    vm.Music.ApplyMedia(Snap(status: MediaStatus.Paused));
    True(!vm.LyricsInside, "paused closes them");
    True(vm.Music.HasMedia, "music detection continues");
    vm.Music.ApplyMedia(Snap());
    vm.Settings.ShowLyrics = false;
    True(!vm.LyricsInside && vm.Music.HasMedia, "hiding lyrics does not stop music detection");
});

Test("music while sizes change: the pill resizes and notifies", () =>
{
    var vm = new IslandViewModel();
    vm.Music.ApplyMedia(Snap());
    var before = vm.Shape.Width;
    var raised = new List<string?>();
    vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
    vm.Settings.ClosedWidth = 300;
    True(vm.Shape.Width > before, "wider pill");
    True(raised.Contains(nameof(vm.Closed)) && raised.Contains(nameof(vm.Metrics)), "view is told");
    vm.Settings.ShowClock = false;
    True(!vm.Closed.Clock, "clock hidden");
});

Test("song and artwork changes: title and artwork are announced once, an unchanged artwork is not", () =>
{
    var music = new MusicViewModel();
    var names = new List<string?>();
    music.PropertyChanged += (_, e) => names.Add(e.PropertyName);
    music.ApplyMedia(Snap());
    music.SetArtwork("a");
    names.Clear();
    music.SetArtwork("a");
    Equal(0, names.Count(n => n == nameof(music.Artwork)));
    music.SetArtwork("b");
    Equal(1, names.Count(n => n == nameof(music.Artwork)));
    names.Clear();
    music.ApplyMedia(Snap(position: 20));
    music.ApplyMedia(Snap(position: 21));
    music.ApplyMedia(Snap(title: "Lagu Lain", position: 0));
    True(names.Contains(nameof(music.Title)), "title announced");
    Equal("Lagu Lain", music.Title);
});

Test("restore defaults brings every new setting back, and the settings survive a restart", () =>
{
    var settings = new AppSettings
    {
        ClosedWidth = 300, ClosedHeight = 40, ExpandedHeight = 280, CornerCurve = 0.6, GlassIntensity = 1.4,
        ShowVisualizer = false, ShowArtwork = false, ShowTitle = false, ShowArtist = false, ShowClock = false,
        LyricsPlacement = LyricsPlacement.Inside, ShowLyrics = false,
    };
    var path = Path.Combine(Path.GetTempPath(), $"nova-1c-{Guid.NewGuid():N}.json");
    try
    {
        var store = new SettingsStore(path);
        True(store.Save(settings), "saved");
        var loaded = store.Load();
        Equal(300.0, loaded.ClosedWidth);
        Equal(40.0, loaded.ClosedHeight);
        Equal(280.0, loaded.ExpandedHeight);
        Equal(0.6, loaded.CornerCurve);
        Equal(1.4, loaded.GlassIntensity);
        Equal(LyricsPlacement.Inside, loaded.LyricsPlacement);
        True(!loaded.ShowVisualizer && !loaded.ShowArtwork && !loaded.ShowTitle && !loaded.ShowArtist && !loaded.ShowClock && !loaded.ShowLyrics, "toggles");
        loaded.Reset();
        var d = new AppSettings();
        Equal(d.ClosedWidth, loaded.ClosedWidth);
        Equal(d.ClosedHeight, loaded.ClosedHeight);
        Equal(d.ExpandedHeight, loaded.ExpandedHeight);
        Equal(d.CornerCurve, loaded.CornerCurve);
        Equal(d.GlassIntensity, loaded.GlassIntensity);
        Equal(d.LyricsPlacement, loaded.LyricsPlacement);
        True(loaded.ShowVisualizer && loaded.ShowArtwork && loaded.ShowTitle && loaded.ShowArtist && loaded.ShowClock && loaded.ShowLyrics, "toggles back on");
        Equal(0.0, new AppSettings { ClosedWidth = double.NaN }.ClosedWidth - 200);
    }
    finally
    {
        File.Delete(path);
    }
});

Test("glass intensity strengthens or softens the material", () =>
{
    var soft = new AppSettings { GlassIntensity = 0.5 }.ResolveTheme(BackdropInfo.Unknown);
    var strong = new AppSettings { GlassIntensity = 1.5 }.ResolveTheme(BackdropInfo.Unknown);
    True(strong.Highlight > soft.Highlight && strong.Border > soft.Border, "stronger highlights and edges");
});

// ---- Stage 1F: dynamic behaviour (hover, auto-collapse, idle) ----
(IslandViewModel Island, HoverBehavior Hover, Func<bool> SetHeld) NewHover(bool media = false)
{
    var held = false;
    var island = new IslandViewModel(new AppSettings());
    if (media) { island.Music.ApplyMedia(Snap()); }
    return (island, new HoverBehavior(island, () => held), () => held = !held);
}

var T0 = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);

Test("hover: the pointer opens Home after a short intent delay, the music page when a song plays", () =>
{
    var (island, hover, _) = NewHover();
    hover.PointerEntered(T0);
    Equal(T0 + HoverBehavior.OpenIntent, hover.NextDue);
    hover.Tick(T0 + TimeSpan.FromMilliseconds(50));
    True(!island.IsExpanded, "not before the delay");
    hover.Tick(T0 + HoverBehavior.OpenIntent);
    Equal(IslandState.Home, island.State);
    Equal(null, hover.NextDue);

    var (playing, hover2, _) = NewHover(media: true);
    hover2.PointerEntered(T0);
    hover2.Tick(T0 + HoverBehavior.OpenIntent);
    Equal(IslandState.Music, playing.State);
});

Test("hover: crossing the edge without stopping opens nothing", () =>
{
    var (island, hover, _) = NewHover();
    hover.PointerEntered(T0);
    hover.PointerLeft(T0 + TimeSpan.FromMilliseconds(60));
    hover.Tick(T0 + TimeSpan.FromSeconds(1));
    True(!island.IsExpanded, "fly-by must not open");
    Equal(null, hover.NextDue);
});

Test("auto-collapse: folds after the delay, and coming back in cancels it (no flicker between pill and panel)", () =>
{
    var (island, hover, _) = NewHover();
    hover.PointerEntered(T0);
    hover.Tick(T0 + HoverBehavior.OpenIntent);
    var t = T0 + TimeSpan.FromSeconds(2);
    hover.PointerLeft(t);
    Equal(t + TimeSpan.FromSeconds(1.2), hover.NextDue);
    hover.Tick(t + TimeSpan.FromSeconds(1));
    True(island.IsExpanded, "still open before the delay");
    hover.PointerEntered(t + TimeSpan.FromSeconds(1.1));      // pointer moved between pill and panel
    hover.Tick(t + TimeSpan.FromSeconds(5));
    True(island.IsExpanded, "re-entering cancels the fold");
    hover.PointerLeft(t + TimeSpan.FromSeconds(6));
    hover.Tick(t + TimeSpan.FromSeconds(7.3));
    Equal(IslandState.Compact, island.State);
    Equal(null, hover.NextDue);
});

Test("auto-collapse: waits while the user is busy, and never folds Settings or the lyrics page", () =>
{
    var (island, hover, toggleHeld) = NewHover();
    island.OpenCommand.Execute(null);
    hover.PointerEntered(T0);
    hover.PointerLeft(T0);
    toggleHeld();                                              // e.g. a slider is being dragged
    hover.Tick(T0 + TimeSpan.FromSeconds(1.3));
    True(island.IsExpanded, "held open");
    True(hover.NextDue is not null, "checks again later");
    toggleHeld();
    hover.Tick(hover.NextDue!.Value);
    Equal(IslandState.Compact, island.State);

    foreach (var page in new[] { island.ShowSettingsCommand, island.ShowLyricsCommand })
    {
        island.OpenCommand.Execute(null);
        page.Execute(null);
        hover.PointerEntered(T0);
        hover.PointerLeft(T0);
        hover.Tick(T0 + TimeSpan.FromSeconds(10));
        True(island.IsExpanded, "Settings and Lyrics stay open");
        island.CollapseCommand.Execute(null);
    }
});

Test("hover options: switching them off is respected, and a keyboard-opened panel is not folded", () =>
{
    var (island, hover, _) = NewHover();
    island.Settings.HoverExpand = false;
    hover.PointerEntered(T0);
    Equal(null, hover.NextDue);
    hover.Tick(T0 + TimeSpan.FromSeconds(1));
    True(!island.IsExpanded, "hover expand off");

    island.Settings.AutoCollapse = false;
    island.OpenCommand.Execute(null);
    hover.PointerLeft(T0);
    Equal(null, hover.NextDue);
    hover.Tick(T0 + TimeSpan.FromSeconds(10));
    True(island.IsExpanded, "auto-collapse off");

    island.Settings.AutoCollapse = true;
    island.CollapseCommand.Execute(null);
    island.OpenCommand.Execute(null);                          // keyboard: the pointer never entered
    Equal(null, hover.NextDue);
    hover.Tick(T0 + TimeSpan.FromSeconds(10));
    True(island.IsExpanded, "nothing to fold");
});

Test("hover: closing by click or Esc clears pending work; disposing stops listening", () =>
{
    var (island, hover, _) = NewHover();
    island.OpenCommand.Execute(null);
    hover.PointerEntered(T0);
    hover.PointerLeft(T0);
    True(hover.NextDue is not null, "fold pending");
    island.CollapseCommand.Execute(null);
    Equal(null, hover.NextDue);
    hover.Dispose();
    island.OpenCommand.Execute(null);
    island.CollapseCommand.Execute(null);                      // no handler left; must not throw
});

Test("idle is minimal by default; the clock only when chosen; options persist and restore", () =>
{
    var settings = new AppSettings();
    True(!ClosedLayout.IdleClock(200, settings), "minimal idle");
    settings.IdleStyle = IdleStyle.Clock;
    True(ClosedLayout.IdleClock(200, settings), "clock idle");
    settings.HoverExpand = false; settings.AutoCollapse = false; settings.AutoCollapseDelay = 99; settings.OnlineLyrics = false;
    Equal(3.0, settings.AutoCollapseDelay);
    settings.AutoCollapseDelay = 0.1;
    Equal(0.4, settings.AutoCollapseDelay);
    var path = Path.Combine(Path.GetTempPath(), "nova-1f-" + Guid.NewGuid() + ".json");
    try
    {
        var store = new SettingsStore(path);
        store.Save(settings);
        var loaded = store.Load();
        True(loaded.IdleStyle == IdleStyle.Clock && !loaded.HoverExpand && !loaded.AutoCollapse && !loaded.OnlineLyrics, "persisted");
        loaded.Reset();
        True(loaded.IdleStyle == IdleStyle.Minimal && loaded.HoverExpand && loaded.AutoCollapse && loaded.OnlineLyrics
            && loaded.AutoCollapseDelay == 1.2, "restored");
    }
    finally { File.Delete(path); }
});

// ---- Stage 1F: lyrics providers (the HTTP layer is faked; these do NOT prove LRCLIB itself works) ----
const string Synced = "[00:01.00]satu\n[00:05.00]dua\n[00:09.00]tiga";
LyricsQuery Q(string title = "Lagu A", string artist = "Artis A", double seconds = 200) => new(title, artist, "Album", TimeSpan.FromSeconds(seconds));
HttpResponseMessage Json(string body, int code = 200) =>
    new((System.Net.HttpStatusCode)code) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
string Track(string name, string artist, string? synced, string? plain = null, double duration = 200, bool instrumental = false) =>
    System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object?>
    {
        ["trackName"] = name, ["artistName"] = artist, ["duration"] = duration, ["instrumental"] = instrumental,
        ["syncedLyrics"] = synced, ["plainLyrics"] = plain,
    });

Test("LRCLIB: a synced answer is parsed, the request carries title, artist, album, length and a User-Agent", () =>
{
    var urls = new List<string>(); string? agent = null;
    var handler = new FakeHandler((r, _) => { urls.Add(r.RequestUri!.PathAndQuery); agent = r.Headers.UserAgent.ToString(); return Task.FromResult(Json(Track("Lagu A", "Artis A", Synced))); });
    var provider = new LrclibProvider(new HttpClient(handler), () => true);
    var result = provider.FindAsync(Q("Lagu & A", "Artis A"), default).GetAwaiter().GetResult()!;
    Equal(LyricsStatus.Found, result.Status);
    Equal(3, result.Document!.Lines.Count);
    Equal("LRCLIB", result.Source);
    True(urls[0].StartsWith("/api/get?track_name=Lagu%20%26%20A&artist_name=Artis%20A&album_name=Album&duration=200"), urls[0]);
    True(agent!.Contains("NovaIsland"), "user agent");
});

Test("LRCLIB: not found, plain-only, instrumental and disabled are told apart", () =>
{
    var notFound = new LrclibProvider(new HttpClient(new FakeHandler((r, _) => Task.FromResult(
        r.RequestUri!.AbsolutePath == "/api/get" ? Json("{}", 404) : Json("[]")))), () => true);
    Equal(null, notFound.FindAsync(Q(), default).GetAwaiter().GetResult());

    var plain = new LrclibProvider(new HttpClient(new FakeHandler((_, _) => Task.FromResult(Json(Track("Lagu A", "Artis A", null, "hanya teks")))) ), () => true);
    var r1 = plain.FindAsync(Q(), default).GetAwaiter().GetResult()!;
    Equal(LyricsStatus.Unavailable, r1.Status);
    True(r1.Message!.Contains("timestamp"), "plain message");

    var inst = new LrclibProvider(new HttpClient(new FakeHandler((_, _) => Task.FromResult(Json(Track("Lagu A", "Artis A", null, null, 200, true))))), () => true);
    True(inst.FindAsync(Q(), default).GetAwaiter().GetResult()!.Message!.Contains("instrumental"), "instrumental");

    var off = new LrclibProvider(new HttpClient(new FakeHandler((_, _) => throw new Exception("must not be called"))), () => false);
    Equal(null, off.FindAsync(Q(), default).GetAwaiter().GetResult());
    Equal(0, off.Requests);
});

Test("LRCLIB: search fallback picks the matching song and rejects another length", () =>
{
    var body = "[" + Track("Lagu A", "Orang Lain", Synced) + "," + Track("Lagu A", "Artis A", Synced, duration: 400) + "," + Track("Lagu A", "Artis A", Synced + "\n[00:12.00]empat", duration: 201) + "]";
    var provider = new LrclibProvider(new HttpClient(new FakeHandler((r, _) => Task.FromResult(
        r.RequestUri!.AbsolutePath == "/api/get" ? Json("{}", 404) : Json(body)))), () => true);
    var result = provider.FindAsync(Q(), default).GetAwaiter().GetResult()!;
    Equal(LyricsStatus.Found, result.Status);
    Equal(4, result.Document!.Lines.Count);
});

Test("LRCLIB: messy metadata is retried in cleaned form", () =>
{
    var seen = new List<string>();
    var provider = new LrclibProvider(new HttpClient(new FakeHandler((r, _) =>
    {
        seen.Add(r.RequestUri!.Query);
        return Task.FromResult(r.RequestUri.AbsolutePath == "/api/get" && r.RequestUri.Query.Contains("track_name=Lagu%20A&artist_name=Artis%20A&")
            ? Json(Track("Lagu A", "Artis A", Synced)) : Json("{}", 404));
    })), () => true);
    var result = provider.FindAsync(Q("Lagu A (feat. Tamu) - Remastered 2011", "Artis A, Tamu"), default).GetAwaiter().GetResult()!;
    Equal(LyricsStatus.Found, result.Status);
    True(seen.Count >= 3, "original get, original search, cleaned get");
    Equal("Lagu A", MetadataNormaliser.CleanTitle("Lagu A (feat. Tamu) - Remastered 2011"));
    Equal("Lagu A", MetadataNormaliser.CleanTitle("Lagu A [Official Video]"));
    Equal("Artis A", MetadataNormaliser.PrimaryArtist("Artis A feat. Tamu"));
    Equal("Artis A", MetadataNormaliser.PrimaryArtist("Artis A, Tamu"));
    Equal("Lagu", MetadataNormaliser.CleanTitle("Lagu"));
    Equal(1, MetadataNormaliser.Variants(Q("Lagu", "Artis")).Count);
});

Test("LRCLIB: offline, bad JSON, timeout and rate limit are Error results, not Not-Found; caller cancel is honoured", () =>
{
    var offline = new LrclibProvider(new HttpClient(new FakeHandler((_, _) => throw new HttpRequestException("down"))), () => true);
    var r = offline.FindAsync(Q(), default).GetAwaiter().GetResult()!;
    Equal(LyricsStatus.Error, r.Status);

    var bad = new LrclibProvider(new HttpClient(new FakeHandler((_, _) => Task.FromResult(Json("<html>")))), () => true);
    Equal(LyricsStatus.Error, bad.FindAsync(Q(), default).GetAwaiter().GetResult()!.Status);

    var slow = new LrclibProvider(new HttpClient(new FakeHandler(async (_, t) => { await Task.Delay(5000, t); return Json("{}"); })),
        () => true, timeout: TimeSpan.FromMilliseconds(80));
    var s = slow.FindAsync(Q(), default).GetAwaiter().GetResult()!;
    Equal(LyricsStatus.Error, s.Status);

    var now = T0;
    var limited = new LrclibProvider(new HttpClient(new FakeHandler((_, _) =>
    {
        var response = Json("{}", 429); response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30)); return Task.FromResult(response);
    })), () => true, clock: () => now);
    Equal(LyricsStatus.Error, limited.FindAsync(Q(), default).GetAwaiter().GetResult()!.Status);
    var sent = limited.Requests;
    Equal(LyricsStatus.Error, limited.FindAsync(Q("Lagu B"), default).GetAwaiter().GetResult()!.Status);
    Equal(sent, limited.Requests);                              // backed off: no request while blocked
    now = T0 + TimeSpan.FromSeconds(31);
    limited.FindAsync(Q("Lagu B"), default).GetAwaiter().GetResult();
    True(limited.Requests > sent, "tries again after Retry-After");

    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();
    var cancelling = new LrclibProvider(new HttpClient(new FakeHandler(async (_, t) => { await Task.Delay(5000, t); return Json("{}"); })), () => true);
    var threw = false;
    try { cancelling.FindAsync(Q(), cancelled.Token).GetAwaiter().GetResult(); } catch (OperationCanceledException) { threw = true; }
    True(threw, "cancellation propagates");
});

Test("lyrics service: errors are not remembered, found and not-found are, local files win and online is the fallback", () =>
{
    var calls = 0;
    var flaky = new FakeProvider(_ => { calls++; return Task.FromResult<LyricsResult?>(calls == 1 ? LyricsResult.Failed("x", "offline") : Found(Synced)); });
    var service = new LyricsService([flaky]);
    Equal(LyricsStatus.Error, service.GetAsync(Q()).GetAwaiter().GetResult().Status);
    Equal(LyricsStatus.Found, service.GetAsync(Q()).GetAwaiter().GetResult().Status);   // asked again
    service.GetAsync(Q()).GetAwaiter().GetResult();
    Equal(2, calls);                                                                    // found is cached

    var local = new FakeProvider(_ => Task.FromResult<LyricsResult?>(Found(Synced, "lokal")));
    var online = new FakeProvider(_ => Task.FromResult<LyricsResult?>(Found(Synced, "online")));
    var both = new LyricsService([local, online]);
    Equal("lokal", both.GetAsync(Q()).GetAwaiter().GetResult().Source);
    Equal(0, online.Calls);

    var none = new FakeProvider(_ => Task.FromResult<LyricsResult?>(null));
    var fallback = new LyricsService([none, online]);
    Equal("online", fallback.GetAsync(Q()).GetAwaiter().GetResult().Source);

    var failing = new LyricsService([new FakeProvider(_ => Task.FromResult<LyricsResult?>(LyricsResult.Failed("a", "offline"))),
        new FakeProvider(_ => Task.FromResult<LyricsResult?>(LyricsResult.Missing("b", "File LRC kosong")))]);
    Equal(LyricsStatus.Unavailable, failing.GetAsync(Q()).GetAwaiter().GetResult().Status); // a real answer beats a failure
});

Test("lyrics status: loading, found, unavailable and error reach the view model and reset on a new song", () =>
{
    var music = new MusicViewModel();
    var gate = new TaskCompletionSource<LyricsResult?>();
    var service = new LyricsService([new FakeProvider(q => q.Title == "Lagu A" ? gate.Task : Task.FromResult<LyricsResult?>(LyricsResult.Failed("x", "Tidak ada koneksi")))]);
    using var coordinator = new LyricsCoordinator(music, service);
    music.ApplyMedia(Snap());
    True(music.LyricsSearching && !music.HasLyrics, "loading");
    gate.SetResult(Found(Synced));
    WaitFor(coordinator.Idle);
    True(music.HasLyrics && !music.LyricsSearching && !music.LyricsUnavailable, "found");
    music.ApplyMedia(Snap(title: "Lagu B"));
    WaitFor(coordinator.Idle);
    True(music.LyricsFailed && music.LyricsUnavailable && !music.HasLyrics, "error shows as failed and lines were reset");
    Equal("Tidak ada koneksi", music.LyricsMessage);
});

// ---- Stage 1G: minimal lyrics idle ----
Test("minimal lyrics: idle, line, gap, hidden lyrics, paused keeps the line, stopped returns to idle", () =>
{
    var vm = new IslandViewModel(new AppSettings());
    Equal(MinimalMode.None, vm.Minimal.Mode);
    Equal(CompactActivity.Idle, vm.Activity);
    var tracks = new List<TrackInfo>();
    vm.Music.TrackChanged += tracks.Add;
    vm.Music.ApplyMedia(Snap(position: 6));
    Equal(CompactActivity.MusicMinimal, vm.Activity);
    True(vm.IsMinimalPill, "minimal pill");
    vm.Music.SetLyrics(tracks[0].Key, Found(Song));
    Equal(MinimalMode.Line, vm.Minimal.Mode);
    Equal("satu", vm.Minimal.Text);
    True(!vm.Minimal.Paused, "playing");
    vm.Music.ApplyMedia(Snap(position: 6, status: MediaStatus.Paused));
    Equal(MinimalMode.Line, vm.Minimal.Mode);
    Equal("satu", vm.Minimal.Text);
    True(vm.Minimal.Paused, "pause indicator");
    vm.Settings.ShowLyrics = false;
    Equal(MinimalMode.Title, vm.Minimal.Mode);
    vm.Settings.ShowLyrics = true;
    vm.Music.ApplyMedia(Snap(status: MediaStatus.Stopped));
    Equal(MinimalMode.None, vm.Minimal.Mode);
    Equal(CompactActivity.Idle, vm.Activity);
});

Test("minimal lyrics: searching, not found, failed and the three not-found behaviours", () =>
{
    var settings = new AppSettings();
    var vm = new IslandViewModel(settings);
    var gate = new TaskCompletionSource<LyricsResult?>();
    var service = new LyricsService([new FakeProvider(_ => gate.Task)]);
    using var coordinator = new LyricsCoordinator(vm.Music, service);
    vm.Music.ApplyMedia(Snap());
    Equal(MinimalMode.Searching, vm.Minimal.Mode);
    gate.SetResult(LyricsResult.Missing("x"));
    WaitFor(coordinator.Idle);
    Equal(MinimalMode.Status, vm.Minimal.Mode);
    Equal("Lirik tidak tersedia", vm.Minimal.Text);
    settings.LyricsNotFound = LyricsNotFound.Title;
    Equal(MinimalMode.Title, vm.Minimal.Mode);
    settings.LyricsNotFound = LyricsNotFound.Idle;
    Equal(MinimalMode.Mark, vm.Minimal.Mode);
    settings.LyricsNotFound = LyricsNotFound.Status;
    vm.Music.ApplyMedia(Snap(title: "Lagu B"));
    var failing = new LyricsService([new FakeProvider(_ => Task.FromResult<LyricsResult?>(LyricsResult.Failed("x", "offline")))]);
    using var second = new LyricsCoordinator(vm.Music, failing);
    vm.Music.ApplyMedia(Snap(title: "Lagu C"));
    WaitFor(second.Idle);
    Equal("Lirik gagal dimuat", vm.Minimal.Text);
});

Test("minimal lyrics: the pill keeps one size while lines change and is slimmer than the old music pill", () =>
{
    var vm = new IslandViewModel(new AppSettings());
    var tracks = new List<TrackInfo>();
    vm.Music.TrackChanged += tracks.Add;
    vm.Music.ApplyMedia(Snap(position: 6));
    vm.Music.SetLyrics(tracks[0].Key, Found(Song));
    var first = vm.Shape;
    vm.Music.ApplyMedia(Snap(position: 11));
    Equal("dua", vm.Minimal.Text);
    Equal(first.Width, vm.Shape.Width);
    Equal(first.Height, vm.Shape.Height);
    True(vm.Shape.Height <= IslandGeometry.For(IslandState.Compact, CompactActivity.Music).Height, "not taller than the old pill");
    True(vm.MinimalFontSize >= 11 && vm.MinimalFontSize <= 20, "font within bounds");
});

Test("minimal lyrics: turning the setting off brings the previous compact layout back", () =>
{
    var vm = new IslandViewModel(new AppSettings { MinimalLyricsIdle = false });
    vm.Music.ApplyMedia(Snap());
    Equal(CompactActivity.Music, vm.Activity);
    vm.Settings.MinimalLyricsIdle = true;
    Equal(CompactActivity.MusicMinimal, vm.Activity);
});

Test("settings 1G: new options are clamped, saved, and restored by Restore Defaults", () =>
{
    var directory = Directory.CreateTempSubdirectory("nova-test-");
    try
    {
        var store = new SettingsStore(Path.Combine(directory.FullName, "settings.json"));
        var s = new AppSettings
        {
            MinimalLyricsIdle = false, LyricsTransition = 9, LyricsNotFound = LyricsNotFound.Title,
            GlassProfile = GlassProfile.Premium, PerformanceInterval = 99, ShowDiskNetwork = false,
        };
        Equal(0.6, s.LyricsTransition);
        Equal(5, s.PerformanceInterval);
        True(store.Save(s), "saved");
        var loaded = store.Load();
        True(!loaded.MinimalLyricsIdle && !loaded.ShowDiskNetwork, "bools");
        Equal(LyricsNotFound.Title, loaded.LyricsNotFound);
        Equal(GlassProfile.Premium, loaded.GlassProfile);
        loaded.Reset();
        True(loaded.MinimalLyricsIdle && loaded.ShowDiskNetwork, "defaults back");
        Equal(0.25, loaded.LyricsTransition);
        Equal(2, loaded.PerformanceInterval);
        Equal(GlassProfile.Balanced, loaded.GlassProfile);
        // an old settings file without the new keys still loads with defaults
        File.WriteAllText(Path.Combine(directory.FullName, "old.json"), "{\"Preset\":\"Rose\"}");
        var old = new SettingsStore(Path.Combine(directory.FullName, "old.json")).Load();
        Equal("Rose", old.Preset);
        True(old.MinimalLyricsIdle, "new default for old files");
    }
    finally
    {
        directory.Delete(true);
    }
});

Test("glass profiles: presets set distinct values, a loaded profile never overwrites saved sliders, opacity mirrors transparency", () =>
{
    var s = new AppSettings();
    s.ApplyGlassProfile(GlassProfile.Subtle);
    var subtle = (s.Transparency, s.Border, s.Overlay);
    s.ApplyGlassProfile(GlassProfile.Premium);
    var premium = (s.Transparency, s.Border, s.Overlay);
    True(subtle.Transparency > premium.Transparency, "subtle is more transparent");
    True(subtle.Border < premium.Border && subtle.Overlay < premium.Overlay, "subtle has less border and tint");
    s.GlassOpacity = 0.3;
    Equal(0.7, Math.Round(s.Transparency, 3));
    s.Transparency = 0.4;
    Equal(0.6, Math.Round(s.GlassOpacity, 3));
    var vm = new IslandViewModel(new AppSettings { GlassProfile = GlassProfile.Subtle, Transparency = 0.33 });
    Equal(0.33, vm.Settings.Transparency);
    vm.Settings.GlassProfile = GlassProfile.Premium;
    Equal(0.52, vm.Settings.Transparency);
});

Test("theme: tint saturation is limited so wallpapers do not colour the glass", () =>
{
    var vivid = ThemeBuilder.FromSource(new Rgb(255, 90, 0));
    var (_, s, l) = vivid.Tint.ToHsl();
    True(s <= 0.21, $"tint saturation {s:0.00}");
    True(l < 0.3, "tint stays dark");
});

Test("performance geometry: Performance is an expanded page and Back returns to System", () =>
{
    var shape = IslandGeometry.For(IslandState.Performance, CompactActivity.Idle);
    Equal(IslandGeometry.PerformanceHeight, shape.Height);
    True(shape.Height + IslandGeometry.TopMargin + 48 < IslandGeometry.HostHeight, "fits the host window");
    var vm = new IslandViewModel(new AppSettings());
    vm.ShowPerformanceCommand.Execute(null);
    Equal(IslandState.Performance, vm.State);
    True(vm.Performance.Active, "sampling starts with the page");
    vm.BackCommand.Execute(null);
    Equal(IslandState.System, vm.State);
    True(!vm.Performance.Active, "sampling stops when the page closes");
});

// ---- Stage 1G: performance data ----
Test("performance: memory usage, percent normalisation and unavailable values", () =>
{
    Equal(75.0, PerformanceMath.MemoryPercent(8_000, 2_000)!.Value);
    Equal(0.0, PerformanceMath.MemoryPercent(8_000, 8_000)!.Value);
    True(PerformanceMath.MemoryPercent(0, 0) is null, "no total");
    True(PerformanceMath.MemoryPercent(100, 200) is null, "available above total");
    True(PerformanceMath.MemoryPercent(100, -1) is null, "negative");
    var m = new MemorySample(8L << 30, 3L << 30);
    Equal(5L << 30, m.UsedBytes);
    Equal(62.5, m.UsedPercent!.Value);
    Equal(100.0, PerformanceMath.Percent(180)!.Value);
    True(PerformanceMath.Percent(double.NaN) is null && PerformanceMath.Percent(-3) is null && PerformanceMath.Percent(null) is null, "bad values are unavailable");
    Equal("N/A", PerformanceMath.FormatPercent(null));
    Equal("43%", PerformanceMath.FormatPercent(43.2));
    Equal("N/A", PerformanceMath.FormatBytes(null));
    Equal("1.5 GB", PerformanceMath.FormatBytes(1610612736));
    Equal("512 B", PerformanceMath.FormatBytes(512));
    Equal("N/A", PerformanceMath.FormatRate(double.PositiveInfinity));
    Equal("2 MB/s", PerformanceMath.FormatRate(2 * 1024 * 1024));
});

Test("performance: rates, cpu from system times and process cpu handle resets and empty intervals", () =>
{
    Equal(500.0, PerformanceMath.Rate(1000, 2000, 2)!.Value);
    True(PerformanceMath.Rate(2000, 1000, 1) is null, "counter reset");
    True(PerformanceMath.Rate(1, 2, 0) is null, "zero interval");
    Equal(50.0, PerformanceMath.CpuFromTimes(0, 0, 0, 50, 100, 0)!.Value);
    True(PerformanceMath.CpuFromTimes(0, 0, 0, 0, 0, 0) is null, "no time passed");
    True(PerformanceMath.CpuFromTimes(0, 0, 0, 200, 100, 0) is null, "idle larger than total");
    Equal(25.0, PerformanceMath.ProcessCpu(TimeSpan.Zero, TimeSpan.FromSeconds(1), 1, 4)!.Value);
    True(PerformanceMath.ProcessCpu(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1), 1, 4) is null, "went backwards");
    True(PerformanceMath.ProcessCpu(TimeSpan.Zero, TimeSpan.FromSeconds(1), 1, 0) is null, "no processors");
});

Test("performance: GPU engine instances are parsed and summed per adapter, so two adapters stay separate", () =>
{
    True(PerformanceMath.TryParseEngineInstance("pid_4_luid_0x00000000_0x0000ABCD_phys_0_eng_3_engtype_3D", out var luid, out var type), "parsed");
    Equal("0x00000000_0x0000abcd", luid);
    Equal("3D", type);
    True(!PerformanceMath.TryParseEngineInstance("garbage", out _, out _), "garbage is ignored");
    var util = PerformanceMath.GpuUtilisationByLuid(new (string, double)[]
    {
        ("pid_1_luid_0x00000000_0x0000AAAA_phys_0_eng_0_engtype_3D", 10),
        ("pid_2_luid_0x00000000_0x0000AAAA_phys_0_eng_0_engtype_3D", 15),
        ("pid_2_luid_0x00000000_0x0000AAAA_phys_0_eng_1_engtype_Copy", 5),
        ("pid_3_luid_0x00000000_0x0000BBBB_phys_0_eng_0_engtype_VideoDecode", 40),
        ("pid_3_luid_0x00000000_0x0000BBBB_phys_0_eng_0_engtype_3D", double.NaN),
        ("not an instance", 99),
    });
    Equal(2, util.Count);
    Equal(25.0, util["0x00000000_0x0000aaaa"]);
    Equal(40.0, util["0x00000000_0x0000bbbb"]);
    Equal("0x00000000_0x0000abcd", PerformanceMath.LuidKey(0, 0xABCD));
});

Test("performance: adapter memory is summed per LUID and the software renderer is hidden when real GPUs exist", () =>
{
    var sums = PerformanceMath.SumByAdapter(new (string, double)[]
    {
        ("luid_0x00000000_0x0000AAAA_phys_0", 100), ("luid_0x00000000_0x0000BBBB_phys_0", 7), ("luid_0x00000000_0x0000AAAA_phys_1", 50), ("x", 5), ("luid_0x00000000_0x0000CCCC_phys_0", -1),
    });
    Equal(2, sums.Count);
    Equal(150L, sums["0x00000000_0x0000aaaa"]);
    GpuSample G(string n, bool soft) => new(n, 0, 0, soft, n, null, null, null);
    var mixed = PerformanceMath.PreferHardware([G("Microsoft Basic Render Driver", true), G("Intel UHD", false), G("NVIDIA MX230", false)]);
    Equal(2, mixed.Count);
    Equal(1, PerformanceMath.PreferHardware([G("Microsoft Basic Render Driver", true)]).Count);
});

Test("performance: history keeps a fixed length and unavailable readings do not break the time axis", () =>
{
    var h = new History(3);
    h.Add(1); h.Add(2); h.Add(3);
    var list = h.Add(null);
    Equal(3, list.Count);
    Equal(2.0, list[0]);
    Equal(0.0, list[2]);
    h.Clear();
    Equal(1, h.Add(5).Count);
});

Test("performance view model: samples only count while active, N/A when unavailable, two GPUs listed and nothing kept after closing", () =>
{
    var vm = new PerformanceViewModel();
    var changes = new List<bool>();
    vm.ActiveChanged += changes.Add;
    var snap = new PerformanceSnapshot
    {
        CpuTotal = 37.4, CpuApp = 1.2, ProcessorName = "Intel(R) Core(TM) i5-8265U", LogicalProcessors = 8,
        Memory = new MemorySample(8L << 30, 2L << 30), AppMemoryBytes = 80L << 20,
        Gpus =
        [
            new GpuSample("Intel(R) UHD Graphics 620", 128L << 20, 4L << 30, false, "a", 12, null, null),
            new GpuSample("NVIDIA GeForce MX230", 2L << 30, 4L << 30, false, "b", null, null, null),
        ],
        NetworkDownBytesPerSecond = 2048,
    };
    vm.Apply(snap);
    True(!vm.HasData, "ignored while closed");
    vm.Active = true;
    Equal("…", vm.CpuTotalText);
    vm.Apply(snap);
    True(vm.HasData, "has data");
    Equal("37%", vm.CpuTotalText);
    Equal("75%", vm.RamPercentText);
    Equal("6 GB", vm.RamUsedText);
    Equal("80 MB", vm.RamAppText);
    Equal(2, vm.Gpus.Count);
    Equal("2 adaptor", vm.GpuCountText);
    True(vm.Gpus[1].Utilization is null && vm.Gpus[1].Temperature is null, "no invented values");
    Equal(12.0, vm.GpuPeak!.Value);
    Equal("N/A", vm.DiskReadText);
    Equal("2 KB/s", vm.NetDownText);
    Equal(1, vm.CpuHistory.Count);
    vm.Active = false;
    Equal(0, vm.CpuHistory.Count);
    True(!vm.HasData && vm.Gpus.Count == 0, "cleared");
    Equal(2, changes.Count);
    vm.Apply(snap);
    True(!vm.HasData, "a late sample cannot revive a closed page");
});

// ---- Stage 2A: auto-hide state machine (Core only; nothing is wired to the window yet) ----
static TimeSpan Sec(double seconds) => TimeSpan.FromSeconds(seconds);
static AutoHideMachine NewMachine(bool enabled = true) => new(new AutoHideOptions(enabled), TimeSpan.Zero);

Test("auto-hide settings: default OFF, 8 s and 60 s, clamped, saved, restored, and old files still load", () =>
{
    var d = new AppSettings();
    True(!d.AutoHide, "off by default");
    Equal(8.0, d.AutoHideTimeout);
    Equal(60.0, d.AutoHideSettingsTimeout);
    True(d.HotZone, "hot zone allowed by default");
    d.AutoHideTimeout = 1; Equal(3.0, d.AutoHideTimeout);
    d.AutoHideTimeout = 500; Equal(30.0, d.AutoHideTimeout);
    d.AutoHideTimeout = double.NaN; Equal(8.0, d.AutoHideTimeout);
    d.AutoHideSettingsTimeout = 1; Equal(10.0, d.AutoHideSettingsTimeout);
    d.AutoHideSettingsTimeout = 9999; Equal(300.0, d.AutoHideSettingsTimeout);
    var directory = Directory.CreateTempSubdirectory("nova-test-");
    try
    {
        var store = new SettingsStore(Path.Combine(directory.FullName, "settings.json"));
        var s = new AppSettings { AutoHide = true, AutoHideTimeout = 12, AutoHideSettingsTimeout = 90, HotZone = false };
        True(store.Save(s), "saved");
        var loaded = store.Load();
        True(loaded.AutoHide && !loaded.HotZone, "bools");
        Equal(12.0, loaded.AutoHideTimeout);
        Equal(90.0, loaded.AutoHideSettingsTimeout);
        var options = AutoHideOptions.From(loaded);
        True(options.Enabled, "options follow settings");
        Equal(Sec(12), options.IdleTimeout);
        loaded.Reset();
        True(!loaded.AutoHide && loaded.HotZone && loaded.AutoHideTimeout == 8, "restore defaults");
        File.WriteAllText(Path.Combine(directory.FullName, "old.json"), "{\"Preset\":\"Rose\"}");
        True(!new SettingsStore(Path.Combine(directory.FullName, "old.json")).Load().AutoHide, "old file: still off");
    }
    finally
    {
        directory.Delete(true);
    }
});

Test("activity classification: every source is Prevents, Extends or Neutral as agreed", () =>
{
    var prevents = new[] { ActivitySource.MusicPlaying, ActivitySource.PrayerPreview, ActivitySource.SettingsOpen, ActivitySource.Dialog, ActivitySource.KeyboardMode, ActivitySource.PointerInside };
    var extends = new[] { ActivitySource.MusicPaused, ActivitySource.MusicStopped, ActivitySource.LyricsPageNoMusic, ActivitySource.PerformancePage, ActivitySource.Notification, ActivitySource.UserInteraction };
    var neutral = new[] { ActivitySource.PointerOutside, ActivitySource.ThemeOrDpiChange, ActivitySource.FullScreen };
    foreach (var x in prevents) { Equal(ActivityClass.Prevents, ActivityRules.Classify(x).Class); }
    foreach (var x in extends) { Equal(ActivityClass.Extends, ActivityRules.Classify(x).Class); }
    foreach (var x in neutral) { Equal(ActivityClass.Neutral, ActivityRules.Classify(x).Class); }
    Equal(Enum.GetValues<ActivitySource>().Length, prevents.Length + extends.Length + neutral.Length);
    // only things that start or announce something wake a hidden island; endings and pages do not
    True(ActivityRules.Classify(ActivitySource.MusicPlaying).RevealsWhenHidden && ActivityRules.Classify(ActivitySource.Notification).RevealsWhenHidden, "start wakes");
    True(!ActivityRules.Classify(ActivitySource.MusicPaused).RevealsWhenHidden && !ActivityRules.Classify(ActivitySource.MusicStopped).RevealsWhenHidden, "end does not wake");
    True(!ActivityRules.Classify(ActivitySource.PointerInside).RevealsWhenHidden, "pointer does not wake");
});

Test("auto-hide: disabled machine never hides", () =>
{
    var m = NewMachine(false);
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(100)));
    Equal(AutoHideState.Visible, m.State);
    Equal(AutoHideAction.None, m.Reveal(RevealReason.Shortcut, Sec(101)));
    Equal(AutoHideAction.None, m.Pulse(ActivitySource.Notification, Sec(102)));
    True(m.NextCheck(Sec(102)) is null, "nothing to schedule");
});

Test("auto-hide: idle timeout boundaries (just before, exactly at, after)", () =>
{
    var m = NewMachine();
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(7.999)));
    Equal(AutoHideState.Visible, m.State);
    Equal(AutoHideAction.BeginHide, m.Update(new AutoHideInputs(), Sec(8)));
    Equal(AutoHideState.Hiding, m.State);
    m.AnimationCompleted(Sec(8.4));
    Equal(AutoHideState.Hidden, m.State);
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(60)));
    var custom = new AutoHideMachine(new AutoHideOptions(true, Sec(3)), TimeSpan.Zero);
    Equal(AutoHideAction.BeginHide, custom.Update(new AutoHideInputs(), Sec(3)));
});

Test("auto-hide: music playing prevents; pause and stop only restart the 8 s timer", () =>
{
    var m = NewMachine();
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(MusicPlaying: true), Sec(1)));
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(MusicPlaying: true), Sec(600)));
    Equal(AutoHideState.Visible, m.State);
    True(m.NextCheck(Sec(600)) is null, "playing: no timer needed");
    // paused at t=600: timer restarts, hides at 608
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(600)));
    m.Pulse(ActivitySource.MusicPaused, Sec(600));
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(607.9)));
    Equal(AutoHideAction.BeginHide, m.Update(new AutoHideInputs(), Sec(608)));
    m.AnimationCompleted(Sec(608.4));
    // a pause or stop while hidden must not wake the island
    Equal(AutoHideAction.None, m.Pulse(ActivitySource.MusicPaused, Sec(700)));
    Equal(AutoHideAction.None, m.Pulse(ActivitySource.MusicStopped, Sec(701)));
    Equal(AutoHideState.Hidden, m.State);
    // playing again wakes it
    Equal(AutoHideAction.BeginReveal, m.Update(new AutoHideInputs(MusicPlaying: true), Sec(702)));
    Equal(AutoHideState.Revealing, m.State);
    m.AnimationCompleted(Sec(702.3));
    Equal(AutoHideState.Visible, m.State);
});

Test("auto-hide: notification reveals, stays for its own duration, then the idle timer runs", () =>
{
    var m = NewMachine();
    m.Update(new AutoHideInputs(), Sec(8));
    m.AnimationCompleted(Sec(8.4));
    Equal(AutoHideAction.BeginReveal, m.Pulse(ActivitySource.Notification, Sec(20), Sec(4.5)));
    m.AnimationCompleted(Sec(20.3));
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(32.4)));
    Equal(AutoHideAction.BeginHide, m.Update(new AutoHideInputs(), Sec(32.5)));
});

Test("auto-hide: burst of notifications causes one hide, not a cycle per notification", () =>
{
    var m = NewMachine();
    var hides = 0;
    var reveals = 0;
    for (var i = 0; i < 50; i++)
    {
        var now = Sec(i * 2.0);
        if (m.Pulse(ActivitySource.Notification, now, Sec(4.5)) == AutoHideAction.BeginReveal) { reveals++; }
        if (m.Update(new AutoHideInputs(), now) == AutoHideAction.BeginHide) { hides++; }
    }
    Equal(0, hides);
    Equal(0, reveals);
    Equal(AutoHideAction.BeginHide, m.Update(new AutoHideInputs(), Sec(120)));
});

Test("auto-hide: prayer preview, dialog and keyboard mode prevent while active and restart the timer when they end", () =>
{
    foreach (var make in new Func<bool, AutoHideInputs>[] { on => new(PrayerPreview: on), on => new(DialogOpen: on), on => new(KeyboardMode: on) })
    {
        var m = NewMachine();
        Equal(AutoHideAction.None, m.Update(make(true), Sec(1)));
        Equal(AutoHideAction.None, m.Update(make(true), Sec(500)));
        Equal(AutoHideAction.None, m.Update(make(false), Sec(500)));
        Equal(AutoHideAction.None, m.Update(make(false), Sec(507.9)));
        Equal(AutoHideAction.BeginHide, m.Update(make(false), Sec(508)));
    }
});

Test("auto-hide: pointer inside prevents; leaving starts a fresh period; pointer outside is neutral", () =>
{
    var m = NewMachine();
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(PointerInside: true), Sec(30)));
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(30)));
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(37.9)));
    Equal(AutoHideAction.None, m.Pulse(ActivitySource.PointerOutside, Sec(37.9)));
    Equal(AutoHideAction.None, m.Pulse(ActivitySource.ThemeOrDpiChange, Sec(37.9)));
    Equal(AutoHideAction.BeginHide, m.Update(new AutoHideInputs(), Sec(38)));
});

Test("auto-hide: user interaction restarts the timer, repeatedly", () =>
{
    var m = NewMachine();
    for (var t = 5.0; t < 50; t += 5)
    {
        m.Pulse(ActivitySource.UserInteraction, Sec(t));
        Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(t)));
    }
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(52.9)));
    Equal(AutoHideAction.BeginHide, m.Update(new AutoHideInputs(), Sec(53)));
});

Test("auto-hide: open panel is closed first (once), then hides after a short settle", () =>
{
    var m = NewMachine();
    var open = new AutoHideInputs(PanelExpanded: true);
    Equal(AutoHideAction.RequestCollapse, m.Update(open, Sec(8)));
    Equal(AutoHideAction.None, m.Update(open, Sec(9)));
    Equal(AutoHideState.Visible, m.State);
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(10)));
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(10.9)));
    Equal(AutoHideAction.BeginHide, m.Update(new AutoHideInputs(), Sec(11)));
});

Test("auto-hide: lyrics and performance pages without music extend once, they do not hold the island", () =>
{
    foreach (var page in new[] { ActivitySource.LyricsPageNoMusic, ActivitySource.PerformancePage })
    {
        var m = NewMachine();
        m.Pulse(page, Sec(20));
        var open = new AutoHideInputs(PanelExpanded: true);
        Equal(AutoHideAction.None, m.Update(open, Sec(27.9)));
        Equal(AutoHideAction.RequestCollapse, m.Update(open, Sec(28)));
        Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(28)));
        Equal(AutoHideAction.BeginHide, m.Update(new AutoHideInputs(), Sec(29)));
    }
});

Test("auto-hide: open settings prevents while used, demotes after 60 s of no input, and the schedule says when", () =>
{
    var m = NewMachine();
    var settings = new AutoHideInputs(SettingsOpen: true, PanelExpanded: true);
    Equal(AutoHideAction.None, m.Update(settings, Sec(1)));
    Equal(AutoHideAction.None, m.Update(settings, Sec(60.9)));
    Equal(Sec(61), m.NextCheck(Sec(60.9))!.Value);
    m.Pulse(ActivitySource.UserInteraction, Sec(50));
    Equal(Sec(110), m.NextCheck(Sec(60.9))!.Value);
    Equal(AutoHideAction.None, m.Update(settings, Sec(109.9)));
    Equal(AutoHideAction.RequestCollapse, m.Update(settings, Sec(110)));
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(110.2)));
    Equal(AutoHideAction.BeginHide, m.Update(new AutoHideInputs(), Sec(111.2)));
});

Test("auto-hide: activity during the hide animation reverses it instead of starting a new cycle", () =>
{
    var m = NewMachine();
    Equal(AutoHideAction.BeginHide, m.Update(new AutoHideInputs(), Sec(8)));
    Equal(AutoHideAction.ReverseHide, m.Pulse(ActivitySource.Notification, Sec(8.2), Sec(4.5)));
    Equal(AutoHideState.Visible, m.State);
    // a stop during the hide must not reverse it
    var n = NewMachine();
    n.Update(new AutoHideInputs(), Sec(8));
    Equal(AutoHideAction.None, n.Pulse(ActivitySource.MusicStopped, Sec(8.1)));
    Equal(AutoHideState.Hiding, n.State);
    // music starting reverses; the visible island stays
    var p = NewMachine();
    p.Update(new AutoHideInputs(), Sec(8));
    Equal(AutoHideAction.ReverseHide, p.Update(new AutoHideInputs(MusicPlaying: true), Sec(8.2)));
    Equal(AutoHideAction.None, p.Update(new AutoHideInputs(MusicPlaying: true), Sec(30)));
    Equal(AutoHideState.Visible, p.State);
});

Test("auto-hide: hover reveal respects the cooldown, shortcut and activity do not", () =>
{
    var m = NewMachine();
    m.Update(new AutoHideInputs(), Sec(8));
    m.AnimationCompleted(Sec(8.4));
    Equal(AutoHideAction.None, m.Reveal(RevealReason.Hover, Sec(8.8)));
    Equal(AutoHideState.Hidden, m.State);
    Equal(AutoHideAction.BeginReveal, m.Reveal(RevealReason.Hover, Sec(8.9)));
    var s = NewMachine();
    s.Update(new AutoHideInputs(), Sec(8));
    s.AnimationCompleted(Sec(8.4));
    Equal(AutoHideAction.BeginReveal, s.Reveal(RevealReason.Shortcut, Sec(8.5)));
    s.AnimationCompleted(Sec(8.8));
    // manual reveal restarts a full idle period
    Equal(AutoHideAction.None, s.Update(new AutoHideInputs(), Sec(16.4)));
    Equal(AutoHideAction.BeginHide, s.Update(new AutoHideInputs(), Sec(16.5)));
    var h = NewMachine();
    h.Update(new AutoHideInputs(), Sec(8));
    Equal(AutoHideAction.ReverseHide, h.Reveal(RevealReason.Hover, Sec(8.1)));
});

Test("auto-hide: a random storm of events never produces two hides without a reveal in between, and never hides while prevented", () =>
{
    var random = new Random(1234);
    var m = NewMachine();
    var inputs = new AutoHideInputs();
    var hiding = false;
    var now = TimeSpan.Zero;
    for (var i = 0; i < 20000; i++)
    {
        now += Sec(random.NextDouble() * 3);
        AutoHideAction action;
        switch (random.Next(7))
        {
            case 0: inputs = inputs with { MusicPlaying = !inputs.MusicPlaying }; action = m.Update(inputs, now); break;
            case 1: inputs = inputs with { PointerInside = !inputs.PointerInside }; action = m.Update(inputs, now); break;
            case 2: action = m.Pulse(ActivitySource.Notification, now, Sec(4.5)); break;
            case 3: action = m.Reveal(RevealReason.Hover, now); break;
            case 4: m.AnimationCompleted(now); hiding = false; continue;
            case 5: inputs = inputs with { PanelExpanded = !inputs.PanelExpanded }; action = m.Update(inputs, now); break;
            default: action = m.Update(inputs, now); break;
        }

        if (action == AutoHideAction.BeginHide)
        {
            True(!hiding, "two hides in a row");
            True(!inputs.MusicPlaying && !inputs.PointerInside && !inputs.PanelExpanded, "hid while prevented");
            hiding = true;
        }
        else if (action is AutoHideAction.ReverseHide or AutoHideAction.BeginReveal)
        {
            hiding = false;
        }
    }
});

Test("auto-hide: full screen beats everything; leaving it restarts the timer", () =>
{
    var m = NewMachine();
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(FullScreen: true), Sec(100)));
    Equal(AutoHideState.Visible, m.State);
    Equal(AutoHideAction.None, m.Reveal(RevealReason.Shortcut, Sec(101)));
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(FullScreen: true, MusicPlaying: true), Sec(102)));
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(110)));
    Equal(AutoHideAction.None, m.Update(new AutoHideInputs(), Sec(117.9)));
    Equal(AutoHideAction.BeginHide, m.Update(new AutoHideInputs(), Sec(118)));
    // while hidden and in full screen nothing wakes it
    m.AnimationCompleted(Sec(118.4));
    m.Update(new AutoHideInputs(FullScreen: true), Sec(120));
    Equal(AutoHideAction.None, m.Pulse(ActivitySource.Notification, Sec(121)));
    Equal(AutoHideState.Hidden, m.State);
});

Test("auto-hide: switching the setting off brings a hidden or hiding island back", () =>
{
    var m = NewMachine();
    m.Update(new AutoHideInputs(), Sec(8));
    m.Options = new AutoHideOptions(false);
    Equal(AutoHideAction.ReverseHide, m.Update(new AutoHideInputs(), Sec(9)));
    Equal(AutoHideState.Visible, m.State);
    m.Options = new AutoHideOptions(true);
    m.Update(new AutoHideInputs(), Sec(30));
    m.AnimationCompleted(Sec(30.4));
    m.Options = new AutoHideOptions(false);
    Equal(AutoHideAction.BeginReveal, m.Update(new AutoHideInputs(), Sec(31)));
});

Test("auto-hide: the machine owns no timers or threads and is cheap to call", () =>
{
    var m = NewMachine();
    var watch = System.Diagnostics.Stopwatch.StartNew();
    for (var i = 0; i < 200000; i++)
    {
        m.Update(new AutoHideInputs(MusicPlaying: i % 2 == 0), Sec(i * 0.001));
    }

    True(watch.ElapsedMilliseconds < 1000, $"200k updates took {watch.ElapsedMilliseconds} ms");
    var fields = typeof(AutoHideMachine).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
    True(fields.All(f => !typeof(IDisposable).IsAssignableFrom(f.FieldType) && !f.FieldType.Name.Contains("Timer")), "no disposable or timer fields");
});

// ---- Stage 2B: hot zone geometry ----
Test("hot zone: 160 x 3 DIP converted with the monitor DPI at 100, 125, 150 and 200 percent", () =>
{
    var expected = new (int Dpi, int Width, int Height)[] { (96, 160, 3), (120, 200, 4), (144, 240, 5), (192, 320, 6) };
    foreach (var (dpi, width, height) in expected)
    {
        var zone = HotZoneGeometry.Compute(hostWidthPixels: 2000, workWidthPixels: 3840, dpi);
        var scaled = new[] { 160 * dpi / 96, (int)Math.Ceiling(3 * dpi / 96.0) };
        Equal(width, zone.Width);
        Equal(height, zone.Height);
        Equal(scaled[0], zone.Width);
        Equal(0, zone.Y);
        Equal((2000 - width) / 2, zone.X);
    }
});

Test("hot zone: never thinner than 2 px, never wider than a quarter of the work area or the host, always centred", () =>
{
    True(HotZoneGeometry.Compute(760, 1920, 48).Height >= 2, "tiny DPI still reachable");
    Equal(1, HotZoneGeometry.Compute(760, 1920, 0).Width > 0 ? 1 : 0);
    var narrow = HotZoneGeometry.Compute(1200, 400, 192);
    Equal(100, narrow.Width);
    var small = HotZoneGeometry.Compute(90, 3000, 192);
    Equal(90, small.Width);
    Equal(0, small.X);
    var odd = HotZoneGeometry.Compute(761, 1920, 96);
    Equal((761 - odd.Width) / 2, odd.X);
});

// ---- Opt-in live check of the real LRCLIB endpoint: dotnet run --project tests/NovaIsland.Core.Tests -- --live-lrclib ----
if (args.Contains("--live-lrclib"))
{
    Test("LIVE LRCLIB: a well-known song returns synced lyrics, a nonsense one is not found, both without errors", () =>
    {
        using var http = new HttpClient();
        var provider = new LrclibProvider(http, () => true);
        var known = provider.FindAsync(new("Never Gonna Give You Up", "Rick Astley", "Whenever You Need Somebody", TimeSpan.FromSeconds(213)), default).GetAwaiter().GetResult();
        Console.WriteLine($"      live known song: {known?.Status.ToString() ?? "null"}, lines={known?.Document?.Lines.Count ?? 0}, message={known?.Message}");
        True(known?.Status == LyricsStatus.Found && known.Document!.Lines.Count > 5, "expected synced lyrics for a well-known song, got " + known?.Status + " " + known?.Message);
        var nonsense = provider.FindAsync(new("zzqx " + Guid.NewGuid().ToString("N"), "qqzz " + Guid.NewGuid().ToString("N"), "", TimeSpan.FromSeconds(100)), default).GetAwaiter().GetResult();
        Console.WriteLine($"      live nonsense song: {nonsense?.Status.ToString() ?? "null"}");
        True(nonsense is null || nonsense.Status == LyricsStatus.Unavailable, "unknown song must be not-found, not an error: " + nonsense?.Status + " " + nonsense?.Message);
    });
}

// ---- Stage 1D: static XAML validation (no WPF needed) ----
Test("XAML files are well-formed with no duplicate names, keys or doubled Style", () =>
{
    var root = AppContext.BaseDirectory;
    while (root is not null && !File.Exists(Path.Combine(root, "NovaIsland.slnx"))) { root = Path.GetDirectoryName(root); }
    if (root is null) { throw new Exception("repository root not found"); }

    var x = System.Xml.Linq.XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");
    var files = Directory.GetFiles(Path.Combine(root, "src", "NovaIsland.App"), "*.xaml", SearchOption.AllDirectories);
    if (files.Length < 10) { throw new Exception("expected the app XAML files, found " + files.Length); }

    foreach (var file in files)
    {
        var doc = System.Xml.Linq.XDocument.Load(file);
        var name = Path.GetFileName(file);

        // x:Name must be unique per file, except inside templates (each template is its own name scope).
        var names = doc.Descendants()
            .Where(e => !e.Ancestors().Any(a => a.Name.LocalName is "ControlTemplate" or "DataTemplate"))
            .Select(e => (string?)e.Attribute(x + "Name")).Where(n => n is not null)
            .GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (names.Count > 0) { throw new Exception(name + ": duplicate x:Name " + string.Join(",", names)); }

        // x:Key must be unique per resource dictionary owner.
        foreach (var owner in doc.Descendants().Where(e => e.Name.LocalName.EndsWith(".Resources", StringComparison.Ordinal) || e.Name.LocalName == "ResourceDictionary"))
        {
            var keys = owner.Elements().Select(e => (string?)e.Attribute(x + "Key")).Where(k => k is not null)
                .GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (keys.Count > 0) { throw new Exception(name + ": duplicate x:Key " + string.Join(",", keys)); }
        }

        // A Style attribute together with a <Type.Style> element is the "set more than once" compile error (MC3024).
        foreach (var element in doc.Descendants().Where(e => e.Attribute("Style") is not null))
        {
            if (element.Elements().Any(c => c.Name.LocalName == element.Name.LocalName + ".Style"))
            {
                throw new Exception(name + ": " + element.Name.LocalName + " sets Style as attribute and as property element");
            }
        }
    }
});

Console.WriteLine($"{total - failures}/{total} passed");
return failures == 0 ? 0 : 1;

sealed class FakeController : IMediaController
{
    public List<string> Calls { get; } = [];

    public Task<bool> TogglePlayPauseAsync() { lock (Calls) { Calls.Add("toggle"); } return Task.FromResult(true); }

    public Task<bool> NextAsync() { lock (Calls) { Calls.Add("next"); } return Task.FromResult(true); }

    public Task<bool> PreviousAsync() { lock (Calls) { Calls.Add("previous"); } return Task.FromResult(true); }

    public Task<bool> SeekAsync(TimeSpan position) { lock (Calls) { Calls.Add($"seek {position.TotalSeconds:0}"); } return Task.FromResult(true); }
}

sealed class FakeProvider(Func<LyricsQuery, Task<LyricsResult?>> find) : ILyricsProvider
{
    public string Name => "fake";

    public int Calls { get; private set; }

    public Task<LyricsResult?> FindAsync(LyricsQuery query, CancellationToken cancellation)
    {
        Calls++;
        return find(query);
    }
}

sealed class FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
}
