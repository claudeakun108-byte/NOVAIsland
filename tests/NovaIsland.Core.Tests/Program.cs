using NovaIsland.Core.Island;
using NovaIsland.Core.Logging;
using NovaIsland.Core.Mvvm;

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

Test("expand twice notifies once", () =>
{
    var vm = new IslandViewModel();
    var changes = 0;
    vm.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(vm.IsExpanded) ? 1 : 0;
    vm.ExpandCommand.Execute(null);
    vm.ExpandCommand.Execute(null);
    True(vm.IsExpanded, "should be expanded");
    Equal(1, changes);
});

Test("collapse while compact does nothing", () =>
{
    var vm = new IslandViewModel();
    var changes = 0;
    vm.PropertyChanged += (_, _) => changes++;
    vm.CollapseCommand.Execute(null);
    Equal(0, changes);
});

Test("clock formats 24-hour time and Indonesian date", () =>
{
    var vm = new IslandViewModel();
    vm.UpdateClock(new DateTime(2026, 12, 14, 17, 5, 0));
    Equal("17:05", vm.Time);
    Equal("Senin, 14 Desember", vm.Date);
});

Test("clock timer waits until the minute boundary", () =>
{
    Equal(TimeSpan.FromSeconds(15), IslandViewModel.UntilNextMinute(new DateTime(2026, 1, 1, 10, 0, 45)));
    Equal(TimeSpan.FromMinutes(1), IslandViewModel.UntilNextMinute(new DateTime(2026, 1, 1, 10, 0, 0)));
});

Test("power text covers known and unknown values", () =>
{
    var status = new StatusModule();
    status.UpdatePower(80, false);
    Equal("80% · Baterai", status.Power);
    status.UpdatePower(null, true);
    Equal("Adaptor", status.Power);
    status.UpdatePower(null, null);
    Equal("Tidak diketahui", status.Power);
});

Test("geometry ends match compact and expanded shapes", () =>
{
    Equal(IslandGeometry.Compact, IslandGeometry.At(0));
    Equal(IslandGeometry.Expanded, IslandGeometry.At(1));
});

Test("compact and panel content never overlap", () =>
{
    for (var p = 0.0; p <= 1.0; p += 0.01)
    {
        True(IslandGeometry.CompactOpacity(p) == 0 || IslandGeometry.PanelOpacity(p) == 0, $"overlap at {p}");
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

Test("host window fits the largest spring overshoot", () =>
{
    var widest = IslandGeometry.At(1.06);
    True(widest.Width + 32 <= IslandGeometry.HostWidth, "width");
    True(widest.Height + 32 <= IslandGeometry.HostHeight, "height");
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
