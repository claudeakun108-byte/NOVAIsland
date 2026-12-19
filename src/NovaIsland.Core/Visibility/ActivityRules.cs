namespace NovaIsland.Core.Visibility;

/// <summary>Everything that can matter to whether the island stays on screen.</summary>
public enum ActivitySource
{
    MusicPlaying,
    MusicPaused,
    MusicStopped,
    LyricsPageNoMusic,
    PerformancePage,
    Notification,
    PrayerPreview,
    SettingsOpen,
    Dialog,
    KeyboardMode,
    PointerInside,
    UserInteraction,
    PointerOutside,
    ThemeOrDpiChange,
    FullScreen,
}

/// <summary>How a source affects auto-hide.</summary>
public enum ActivityClass
{
    /// <summary>Does not influence visibility.</summary>
    Neutral,

    /// <summary>Restarts the idle timer; the island may hide once the timer runs out again.</summary>
    Extends,

    /// <summary>Keeps the island visible for as long as the condition holds.</summary>
    Prevents,
}

/// <summary>Class of a source, and whether it may bring a hidden island back.</summary>
public readonly record struct ActivityRule(ActivityClass Class, bool RevealsWhenHidden);

/// <summary>
/// The classification table. Priority when several apply: full screen beats everything, then Prevents, then Extends,
/// then Neutral. Pages that are merely open (Lyrics without music, Performance) only extend: they never hold the
/// island for ever.
/// </summary>
public static class ActivityRules
{
    public static ActivityRule Classify(ActivitySource source) => source switch
    {
        ActivitySource.MusicPlaying => new(ActivityClass.Prevents, true),
        ActivitySource.PrayerPreview => new(ActivityClass.Prevents, true),
        ActivitySource.SettingsOpen => new(ActivityClass.Prevents, true),
        ActivitySource.Dialog => new(ActivityClass.Prevents, true),
        ActivitySource.KeyboardMode => new(ActivityClass.Prevents, true),
        ActivitySource.PointerInside => new(ActivityClass.Prevents, false),
        ActivitySource.Notification => new(ActivityClass.Extends, true),
        // Something ending is not a reason to wake a hidden island, but it does restart the timer while visible.
        ActivitySource.MusicPaused => new(ActivityClass.Extends, false),
        ActivitySource.MusicStopped => new(ActivityClass.Extends, false),
        ActivitySource.LyricsPageNoMusic => new(ActivityClass.Extends, false),
        ActivitySource.PerformancePage => new(ActivityClass.Extends, false),
        ActivitySource.UserInteraction => new(ActivityClass.Extends, false),
        ActivitySource.PointerOutside => new(ActivityClass.Neutral, false),
        ActivitySource.ThemeOrDpiChange => new(ActivityClass.Neutral, false),
        ActivitySource.FullScreen => new(ActivityClass.Neutral, false),
        _ => new(ActivityClass.Neutral, false),
    };
}
