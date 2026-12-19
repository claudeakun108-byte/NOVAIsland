// A stand-in media player used only by the Windows smoke test. It registers a REAL Windows media session
// (System Media Transport Controls), so NOVA Island's detection, metadata, artwork, buttons and lyrics can be
// exercised through the same Windows API a music player uses. It plays no sound.
//
//   MediaFixture <artwork.png> <log file>
//   stdin commands: song <0|1> | play | pause | stop | quit
using Windows.Media;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Streams;

var artwork = args[0];
var logFile = args[1];
void Log(string text) { lock (logFile) { File.AppendAllText(logFile, text + Environment.NewLine); } }

var songs = new[]
{
    (Title: "Fixture Song", Artist: "Fixture Artist", Seconds: 180),
    (Title: "Fixture Song Two", Artist: "Fixture Artist", Seconds: 200),
    (Title: "Fixture Song Three", Artist: "Fixture Artist", Seconds: 210),
};
var current = 0;

using var player = new MediaPlayer();
player.CommandManager.IsEnabled = false;
var smtc = player.SystemMediaTransportControls;
var picture = RandomAccessStreamReference.CreateFromFile(await StorageFile.GetFileFromPathAsync(Path.GetFullPath(artwork)));

void Publish(int index, MediaPlaybackStatus status)
{
    current = index;
    var song = songs[index];
    smtc.IsEnabled = true;
    smtc.IsPlayEnabled = true;
    smtc.IsPauseEnabled = true;
    smtc.IsNextEnabled = true;
    smtc.IsPreviousEnabled = true;
    smtc.PlaybackStatus = status;
    var updater = smtc.DisplayUpdater;
    updater.Type = MediaPlaybackType.Music;
    updater.MusicProperties.Title = song.Title;
    updater.MusicProperties.Artist = song.Artist;
    updater.MusicProperties.AlbumTitle = "Fixture Album";
    updater.Thumbnail = picture;
    updater.Update();
    smtc.UpdateTimelineProperties(new SystemMediaTransportControlsTimelineProperties
    {
        StartTime = TimeSpan.Zero,
        MinSeekTime = TimeSpan.Zero,
        Position = TimeSpan.Zero,
        MaxSeekTime = TimeSpan.FromSeconds(song.Seconds),
        EndTime = TimeSpan.FromSeconds(song.Seconds),
    });
    Log($"published {song.Title} {status}");
}

smtc.ButtonPressed += (_, e) =>
{
    Log($"pressed {e.Button}");
    switch (e.Button)
    {
        case SystemMediaTransportControlsButton.Play: smtc.PlaybackStatus = MediaPlaybackStatus.Playing; break;
        case SystemMediaTransportControlsButton.Pause: smtc.PlaybackStatus = MediaPlaybackStatus.Paused; break;
        case SystemMediaTransportControlsButton.Next: Publish(1, MediaPlaybackStatus.Playing); break;
        case SystemMediaTransportControlsButton.Previous: Publish(0, MediaPlaybackStatus.Playing); break;
    }
};
smtc.PlaybackPositionChangeRequested += (_, e) => Log($"seek {(int)e.RequestedPlaybackPosition.TotalSeconds}");

Publish(0, MediaPlaybackStatus.Playing);
Log("ready");

string? line;
while ((line = Console.In.ReadLine()) is not null)
{
    var parts = line.Trim().Split(' ');
    switch (parts[0])
    {
        case "song": Publish(int.Parse(parts[1]), MediaPlaybackStatus.Playing); break;
        case "play": smtc.PlaybackStatus = MediaPlaybackStatus.Playing; break;
        case "pause": smtc.PlaybackStatus = MediaPlaybackStatus.Paused; break;
        case "stop": smtc.PlaybackStatus = MediaPlaybackStatus.Stopped; break;
        case "quit": return;
    }

    Log($"command {line.Trim()}");
}
