using System.Text;

namespace NovaIsland.Core.Music;

/// <summary>
/// Lyrics from .lrc files the user chose: one file picked for a song, or a folder searched by name
/// ("Artist - Title.lrc" or "Title.lrc"). The folder is listed once and kept until <see cref="Rescan"/>.
/// </summary>
public sealed class LocalLrcProvider(Func<string?> folder, Func<string, string?> chosenFile) : ILyricsProvider
{
    private const long MaxBytes = 2 * 1024 * 1024;

    private string? _indexedFolder;
    private Dictionary<string, string> _index = [];

    public string Name => "File LRC lokal";

    public int Scans { get; private set; }

    public void Rescan() => _indexedFolder = null;

    public async Task<LyricsResult?> FindAsync(LyricsQuery query, CancellationToken cancellation)
    {
        var chosen = chosenFile(query.Key);
        if (!string.IsNullOrWhiteSpace(chosen))
        {
            return File.Exists(chosen)
                ? await ReadAsync(chosen, cancellation).ConfigureAwait(false)
                : LyricsResult.Missing(Name, "File LRC yang dipilih tidak ditemukan");
        }

        var path = await Task.Run(() => Match(query), cancellation).ConfigureAwait(false);
        return path is null ? null : await ReadAsync(path, cancellation).ConfigureAwait(false);
    }

    private string? Match(LyricsQuery query)
    {
        var directory = folder();
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return null;
        }

        if (!string.Equals(_indexedFolder, directory, StringComparison.Ordinal))
        {
            Scans++;
            _index = [];
            try
            {
                foreach (var file in Directory.EnumerateFiles(directory, "*.lrc", SearchOption.TopDirectoryOnly))
                {
                    _index.TryAdd(TrackInfo.Normalise(Path.GetFileNameWithoutExtension(file)), file);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _index = [];
            }

            _indexedFolder = directory;
        }

        var title = TrackInfo.Normalise(query.Title);
        var artist = TrackInfo.Normalise(query.Artist);
        foreach (var name in new[] { $"{artist} - {title}", $"{title} - {artist}", title })
        {
            if (name.Length > 0 && _index.TryGetValue(name, out var found))
            {
                return found;
            }
        }

        return null;
    }

    private async Task<LyricsResult> ReadAsync(string path, CancellationToken cancellation)
    {
        try
        {
            if (new FileInfo(path).Length > MaxBytes)
            {
                return LyricsResult.Missing(Name, "File LRC terlalu besar");
            }

            string text;
            using (var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            {
                text = await reader.ReadToEndAsync(cancellation).ConfigureAwait(false);
            }

            var document = LrcParser.Parse(text);
            if (document.Lines.Count == 0)
            {
                return LyricsResult.Missing(Name, document.IsSynced
                    ? "File LRC kosong"
                    : "File LRC tidak memiliki timestamp, jadi tidak bisa disinkronkan");
            }

            return new LyricsResult(LyricsStatus.Found, document, Path.GetFileName(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return LyricsResult.Missing(Name, "File LRC tidak bisa dibaca");
        }
    }
}
