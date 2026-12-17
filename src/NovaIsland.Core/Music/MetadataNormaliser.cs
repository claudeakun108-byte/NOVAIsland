using System.Text.RegularExpressions;

namespace NovaIsland.Core.Music;

/// <summary>
/// Players decorate titles ("Song (feat. X) - Remastered 2011", "[Official Video]") and join artists ("A, B").
/// Lyrics databases index the plain names, so a lookup tries the original first and then this cleaned form.
/// </summary>
public static partial class MetadataNormaliser
{
    [GeneratedRegex(@"\s*[\(\[][^\)\]]*\b(feat|ft|featuring|with|remaster(ed)?|remix|live|version|edit|mono|stereo|deluxe|bonus|official|lyrics?|video|audio|explicit|clean)\b[^\)\]]*[\)\]]", RegexOptions.IgnoreCase)]
    private static partial Regex Bracketed();

    [GeneratedRegex(@"\s+[-–—]\s+(\d{4}\s+)?(remaster(ed)?|remix|live|mono|stereo|single version|radio edit|album version|bonus track|deluxe|\d{4}\s+version)\b.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Suffix();

    [GeneratedRegex(@"\s+(feat\.?|ft\.?|featuring)\s+.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Featuring();

    [GeneratedRegex(@"\s*(,|;|&|\bx\b|\band\b|/)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex ArtistSeparator();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    public static string CleanTitle(string title)
    {
        var text = title ?? "";
        text = Bracketed().Replace(text, "");
        text = Suffix().Replace(text, "");
        text = Featuring().Replace(text, "");
        return Spaces().Replace(text, " ").Trim();
    }

    /// <summary>The first artist of a joined list ("A, B" and "A feat. B" give "A").</summary>
    public static string PrimaryArtist(string artist)
    {
        var text = Featuring().Replace(artist ?? "", "");
        var first = ArtistSeparator().Split(text, 2)[0];
        return Spaces().Replace(first, " ").Trim();
    }

    /// <summary>The queries to try, most exact first, without repeats.</summary>
    public static IReadOnlyList<LyricsQuery> Variants(LyricsQuery query)
    {
        var list = new List<LyricsQuery> { query };
        var cleaned = query with { Title = CleanTitle(query.Title), Artist = PrimaryArtist(query.Artist) };
        if (cleaned.Title.Length > 0 && cleaned.Artist.Length > 0
            && (cleaned.Title != query.Title || cleaned.Artist != query.Artist))
        {
            list.Add(cleaned);
        }

        return list;
    }
}
