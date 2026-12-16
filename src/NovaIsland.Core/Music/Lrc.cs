using System.Globalization;
using System.Text.RegularExpressions;

namespace NovaIsland.Core.Music;

public sealed record LyricsDocument(IReadOnlyList<LyricLine> Lines, bool IsSynced, string? Title = null, string? Artist = null);

/// <summary>Reads the LRC format: [mm:ss.xx] lines, several stamps per line, [offset:], and ignorable tags.</summary>
public static partial class LrcParser
{
    public const int MaxLines = 3000;

    [GeneratedRegex(@"\[(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?\]")]
    private static partial Regex Stamp();

    [GeneratedRegex(@"^\[([A-Za-z]+):(.*)\]$")]
    private static partial Regex Tag();

    [GeneratedRegex(@"<\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?>")]
    private static partial Regex WordStamp();

    /// <summary>Never throws. Text without any timestamp gives a document with IsSynced false.</summary>
    public static LyricsDocument Parse(string? text)
    {
        var timed = new List<LyricLine>();
        var plain = 0;
        string? title = null;
        string? artist = null;
        var offset = TimeSpan.Zero;

        foreach (var raw in (text ?? "").Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim().TrimStart('﻿');
            if (line.Length == 0)
            {
                continue;
            }

            var tag = Tag().Match(line);
            if (tag.Success && !Stamp().IsMatch(line))
            {
                var value = tag.Groups[2].Value.Trim();
                switch (tag.Groups[1].Value.ToLowerInvariant())
                {
                    case "ti": title = value; break;
                    case "ar": artist = value; break;
                    case "offset" when int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var ms):
                        offset = TimeSpan.FromMilliseconds(Math.Clamp(ms, -60000, 60000));
                        break;
                }

                continue;
            }

            var stamps = new List<TimeSpan>();
            var position = 0;
            while (position < line.Length && Stamp().Match(line, position) is { Success: true, Index: var index } match && index == position)
            {
                stamps.Add(ToTime(match));
                position += match.Length;
            }

            if (stamps.Count == 0)
            {
                plain++;
                continue;
            }

            var words = WordStamp().Replace(line[position..], "").Trim();
            foreach (var stamp in stamps)
            {
                timed.Add(new LyricLine(stamp, words));
            }

            if (timed.Count >= MaxLines)
            {
                break;
            }
        }

        if (timed.Count == 0)
        {
            return new LyricsDocument([], false, title, artist);
        }

        // Positive offset makes lyrics appear sooner. Stamps out of order are put in order; ties keep file order.
        var ordered = timed
            .Select((l, i) => (Line: l with { Start = Max0(l.Start - offset) }, i))
            .OrderBy(x => x.Line.Start).ThenBy(x => x.i)
            .Select(x => x.Line)
            .ToList();
        return new LyricsDocument(ordered, true, title, artist);
    }

    private static TimeSpan Max0(TimeSpan value) => value < TimeSpan.Zero ? TimeSpan.Zero : value;

    private static TimeSpan ToTime(Match match)
    {
        var minutes = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var seconds = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        var fraction = 0.0;
        if (match.Groups[3].Success)
        {
            var digits = match.Groups[3].Value;
            fraction = int.Parse(digits, CultureInfo.InvariantCulture) / Math.Pow(10, digits.Length);
        }

        return TimeSpan.FromSeconds((minutes * 60) + seconds + fraction);
    }
}
