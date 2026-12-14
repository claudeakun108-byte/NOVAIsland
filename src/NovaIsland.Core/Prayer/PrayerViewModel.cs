using System.Globalization;
using NovaIsland.Core.Mvvm;

namespace NovaIsland.Core.Prayer;

public sealed record PrayerTime(string Name, TimeOnly Time);

public static class PrayerSchedule
{
    /// <summary>The next entry after <paramref name="now"/>, wrapping to the first entry of the next day.</summary>
    public static (PrayerTime Prayer, TimeSpan Remaining) Next(IReadOnlyList<PrayerTime> day, DateTime now)
    {
        foreach (var entry in day)
        {
            var at = now.Date + entry.Time.ToTimeSpan();
            if (at > now)
            {
                return (entry, at - now);
            }
        }

        return (day[0], now.Date.AddDays(1) + day[0].Time.ToTimeSpan() - now);
    }
}

public sealed record PrayerRow(string Name, string Time, bool IsNext);

/// <summary>
/// No prayer times are calculated yet (stage 1C). The preview uses deliberately round sample times and is
/// always labelled, so it cannot be mistaken for a real schedule.
/// </summary>
public sealed class PrayerViewModel : ObservableObject
{
    private static readonly PrayerTime[] Sample =
    [
        new("Subuh", new TimeOnly(4, 30)),
        new("Zuhur", new TimeOnly(12, 0)),
        new("Asar", new TimeOnly(15, 30)),
        new("Magrib", new TimeOnly(18, 0)),
        new("Isya", new TimeOnly(19, 30)),
    ];

    private bool _isPreview;
    private string _nextName = "";
    private string _countdown = "";
    private IReadOnlyList<PrayerRow> _rows = [];

    public PrayerViewModel()
    {
        StartPreviewCommand = new RelayCommand(() => IsPreview = true);
        StopPreviewCommand = new RelayCommand(() => IsPreview = false);
    }

    public RelayCommand StartPreviewCommand { get; }

    public RelayCommand StopPreviewCommand { get; }

    public bool IsPreview
    {
        get => _isPreview;
        private set => Set(ref _isPreview, value);
    }

    public string NextName
    {
        get => _nextName;
        private set => Set(ref _nextName, value);
    }

    public string Countdown
    {
        get => _countdown;
        private set => Set(ref _countdown, value);
    }

    public IReadOnlyList<PrayerRow> Rows
    {
        get => _rows;
        private set => Set(ref _rows, value);
    }

    public void Update(DateTime now)
    {
        var (next, remaining) = PrayerSchedule.Next(Sample, now);
        Countdown = TimeSpan.FromSeconds(Math.Ceiling(remaining.TotalSeconds))
            .ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
        if (next.Name != NextName)
        {
            NextName = next.Name;
            Rows = [.. Sample.Select(p => new PrayerRow(
                p.Name, p.Time.ToString("HH:mm", CultureInfo.InvariantCulture), p.Name == next.Name))];
        }
    }
}
