using NovaIsland.Core.Island;
using NovaIsland.Core.Logging;
using NovaIsland.Core.Music;
using NovaIsland.Core.Mvvm;
using NovaIsland.Core.Prayer;
using NovaIsland.Core.Rendering;
using NovaIsland.Core.Settings;
using NovaIsland.Core.Status;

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

Test("music preview plays, pauses, skips and loops", () =>
{
    var music = new MusicViewModel();
    music.StartPreviewCommand.Execute(null);
    music.Advance(TimeSpan.FromSeconds(6));
    Equal(1, music.CurrentIndex);
    music.PlayPauseCommand.Execute(null);
    music.Advance(TimeSpan.FromSeconds(6));
    Equal("00:06", music.PositionText);
    music.NextCommand.Execute(null);
    Equal("00:10", music.PositionText);
    music.PlayPauseCommand.Execute(null);
    music.Advance(TimeSpan.FromSeconds(25));
    Equal("00:05", music.PositionText);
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

Test("settings survive a round trip and a damaged file", () =>
{
    var directory = Directory.CreateTempSubdirectory("nova-test-");
    try
    {
        var path = Path.Combine(directory.FullName, "settings.json");
        var store = new SettingsStore(path);
        True(store.Load().LiveBlur, "default");
        True(store.Save(new AppSettings { LiveBlur = false }), "saved");
        True(!store.Load().LiveBlur, "reloaded");
        File.WriteAllText(path, "{ not json");
        True(store.Load().LiveBlur, "defaults after damage");
    }
    finally
    {
        directory.Delete(recursive: true);
    }
});

Test("backdrop blur keeps a flat colour and shrinks the image", () =>
{
    var source = Enumerable.Repeat(unchecked((int)0xFF808080), 64 * 32).ToArray();
    var result = BackdropBlur.Process(source, 64, 32);
    Equal(8 * 4, result.Length);
    True(result.All(p => p == unchecked((int)0xFF808080)), "colour changed");
});

Test("every state has a shape and morphs end exactly", () =>
{
    foreach (var state in Enum.GetValues<IslandState>())
    {
        var shape = IslandGeometry.For(state);
        Equal(shape, IslandGeometry.Lerp(IslandGeometry.For(IslandState.Compact), shape, 1));
    }
});

Test("spring starts at 0, ends at 1 and overshoots slightly", () =>
{
    Equal(0.0, Spring.Evaluate(0));
    Equal(1.0, Spring.Evaluate(1));
    var peak = Enumerable.Range(0, 1001).Max(i => Spring.Evaluate(i / 1000.0));
    True(peak is > 1.0 and < 1.06, $"peak {peak}");
    True(Math.Abs(Spring.Evaluate(0.999) - 1) < 0.005, "jump at the end");
});

Test("host window fits every shape with spring overshoot", () =>
{
    foreach (var from in Enum.GetValues<IslandState>())
    {
        foreach (var to in Enum.GetValues<IslandState>())
        {
            var peak = IslandGeometry.Lerp(IslandGeometry.For(from), IslandGeometry.For(to), 1.06);
            True(peak.Width + 24 <= IslandGeometry.HostWidth, $"width {from}>{to}");
            True(peak.Height + 24 <= IslandGeometry.HostHeight, $"height {from}>{to}");
        }
    }
});

Test("placement centres at 100% scaling", () =>
    Equal(new PixelRect(750, 0, 420, 284), Placement.TopCenter(new PixelRect(0, 0, 1920, 1040), 420, 284, 96)));

Test("placement scales on a monitor left of the primary", () =>
    Equal(new PixelRect(-1275, 40, 630, 426), Placement.TopCenter(new PixelRect(-1920, 40, 1920, 1040), 420, 284, 144)));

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
