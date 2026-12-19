using NovaIsland.Core.Settings;

namespace NovaIsland.Core.Visibility;

public enum AutoHideState
{
    Visible,
    Hiding,
    Hidden,
    Revealing,
}

/// <summary>What the host (window) should do after a call. The machine itself never animates or touches the window.</summary>
public enum AutoHideAction
{
    None,
    BeginHide,
    BeginReveal,

    /// <summary>Activity arrived mid-hide: turn the animation around instead of starting a new cycle.</summary>
    ReverseHide,

    /// <summary>The idle time ran out while the panel is open: close the panel first, the hide follows.</summary>
    RequestCollapse,
}

public enum RevealReason
{
    Activity,
    Hover,
    Shortcut,
}

public sealed record AutoHideOptions(
    bool Enabled = false,
    TimeSpan IdleTimeout = default,
    TimeSpan SettingsTimeout = default,
    TimeSpan RevealCooldown = default,
    TimeSpan CollapseSettle = default)
{
    public TimeSpan IdleTimeout { get; init; } = IdleTimeout == default ? TimeSpan.FromSeconds(8) : IdleTimeout;
    public TimeSpan SettingsTimeout { get; init; } = SettingsTimeout == default ? TimeSpan.FromSeconds(60) : SettingsTimeout;

    /// <summary>After a hide completes, hover cannot reveal again for this long (stops flicker at the edge).</summary>
    public TimeSpan RevealCooldown { get; init; } = RevealCooldown == default ? TimeSpan.FromMilliseconds(500) : RevealCooldown;

    /// <summary>Pause between the panel closing and the hide starting.</summary>
    public TimeSpan CollapseSettle { get; init; } = CollapseSettle == default ? TimeSpan.FromSeconds(1) : CollapseSettle;

    public static AutoHideOptions From(AppSettings settings) => new(
        settings.AutoHide,
        TimeSpan.FromSeconds(settings.AutoHideTimeout),
        TimeSpan.FromSeconds(settings.AutoHideSettingsTimeout));
}

/// <summary>Conditions that hold right now. Each flag is reported by its owner; the machine reads them, it never polls.</summary>
public readonly record struct AutoHideInputs(
    bool MusicPlaying = false,
    bool PrayerPreview = false,
    bool SettingsOpen = false,
    bool DialogOpen = false,
    bool KeyboardMode = false,
    bool PointerInside = false,
    bool PanelExpanded = false,
    bool FullScreen = false);

/// <summary>
/// Pure auto-hide state machine. Time is passed in (a monotonic <see cref="TimeSpan"/>), so it has no timers and
/// is fully testable. The host calls <see cref="Update"/> when an input changes or the one-shot timer from
/// <see cref="NextCheck"/> fires, <see cref="Pulse"/> for events, and <see cref="AnimationCompleted"/> when its
/// hide/reveal animation ends.
/// </summary>
public sealed class AutoHideMachine
{
    private AutoHideInputs _inputs;
    private TimeSpan _deadline;
    private TimeSpan _lastInteraction;
    private TimeSpan _hiddenAt = TimeSpan.MinValue;
    private bool _collapseRequested;

    public AutoHideMachine(AutoHideOptions options, TimeSpan now)
    {
        Options = options;
        _deadline = now + options.IdleTimeout;
        _lastInteraction = now;
    }

    public AutoHideOptions Options { get; set; }

    public AutoHideState State { get; private set; } = AutoHideState.Visible;

    /// <summary>When the idle timer runs out (it may still be held back by a Prevents condition).</summary>
    public TimeSpan Deadline => _deadline;

    /// <summary>An event happened (notification, interaction, music paused/stopped, page opened...).</summary>
    /// <param name="hold">Extra time the event itself stays on screen before the idle timer starts (a notice).</param>
    public AutoHideAction Pulse(ActivitySource source, TimeSpan now, TimeSpan hold = default)
    {
        var rule = ActivityRules.Classify(source);
        if (rule.Class == ActivityClass.Neutral)
        {
            return AutoHideAction.None;
        }

        if (source == ActivitySource.UserInteraction)
        {
            _lastInteraction = now;
        }

        Extend(now + hold);
        return rule.RevealsWhenHidden ? React(now) : AutoHideAction.None;
    }

    /// <summary>A person asked for the island: hover intent in the hot zone, or the shortcut.</summary>
    public AutoHideAction Reveal(RevealReason reason, TimeSpan now)
    {
        if (!Options.Enabled || _inputs.FullScreen)
        {
            return AutoHideAction.None;
        }

        _lastInteraction = now;
        Extend(now);
        switch (State)
        {
            case AutoHideState.Hiding:
                State = AutoHideState.Visible;
                return AutoHideAction.ReverseHide;
            case AutoHideState.Hidden:
                if (reason == RevealReason.Hover && now - _hiddenAt < Options.RevealCooldown)
                {
                    return AutoHideAction.None;
                }

                State = AutoHideState.Revealing;
                return AutoHideAction.BeginReveal;
            default:
                return AutoHideAction.None;
        }
    }

    /// <summary>The host finished its hide or reveal animation.</summary>
    public void AnimationCompleted(TimeSpan now)
    {
        if (State == AutoHideState.Hiding)
        {
            State = AutoHideState.Hidden;
            _hiddenAt = now;
        }
        else if (State == AutoHideState.Revealing)
        {
            State = AutoHideState.Visible;
        }
    }

    /// <summary>Feed the current conditions (on any change, and when the timer fires).</summary>
    public AutoHideAction Update(AutoHideInputs inputs, TimeSpan now)
    {
        var previous = _inputs;
        _inputs = inputs;

        if (!Options.Enabled)
        {
            return Disable();
        }

        if (inputs.FullScreen)
        {
            // Full screen beats everything: the host hides the window itself, and the machine neither hides nor reveals.
            return AutoHideAction.None;
        }

        if (previous.FullScreen)
        {
            Extend(now);
        }

        var risen = Rising(previous, inputs);
        // The panel closed because we asked it to (idle ran out): only the short settle remains, not a new full period.
        var collapsedByUs = previous.PanelExpanded && !inputs.PanelExpanded && _collapseRequested;
        if (collapsedByUs)
        {
            _deadline = now + Options.CollapseSettle;
        }
        else if (Falling(previous, inputs))
        {
            // Leaving a keep-visible condition starts a fresh idle period.
            Extend(now);
        }

        if (previous.PanelExpanded && !inputs.PanelExpanded)
        {
            Extend(now - Options.IdleTimeout + Options.CollapseSettle);
        }

        if (!inputs.PanelExpanded)
        {
            _collapseRequested = false;
        }

        if (risen)
        {
            _lastInteraction = now;
            Extend(now);
            var reaction = React(now);
            if (reaction != AutoHideAction.None)
            {
                return reaction;
            }
        }

        return State == AutoHideState.Visible ? CheckHide(now) : AutoHideAction.None;
    }

    /// <summary>The next moment worth waking up for, or null when only an event can change anything (no polling).</summary>
    public TimeSpan? NextCheck(TimeSpan now)
    {
        if (!Options.Enabled || State != AutoHideState.Visible || _inputs.FullScreen)
        {
            return null;
        }

        if (HardPrevents())
        {
            return null;
        }

        var at = _deadline;
        if (_inputs.SettingsOpen)
        {
            at = Max(at, _lastInteraction + Options.SettingsTimeout);
        }

        return at < now ? now : at;
    }

    private AutoHideAction CheckHide(TimeSpan now)
    {
        if (Prevents(now) || now < _deadline)
        {
            return AutoHideAction.None;
        }

        if (_inputs.PanelExpanded)
        {
            if (_collapseRequested)
            {
                return AutoHideAction.None;
            }

            _collapseRequested = true;
            return AutoHideAction.RequestCollapse;
        }

        State = AutoHideState.Hiding;
        return AutoHideAction.BeginHide;
    }

    private AutoHideAction React(TimeSpan now)
    {
        if (!Options.Enabled || _inputs.FullScreen)
        {
            return AutoHideAction.None;
        }

        switch (State)
        {
            case AutoHideState.Hiding:
                State = AutoHideState.Visible;
                return AutoHideAction.ReverseHide;
            case AutoHideState.Hidden:
                State = AutoHideState.Revealing;
                return AutoHideAction.BeginReveal;
            default:
                return AutoHideAction.None;
        }
    }

    private AutoHideAction Disable()
    {
        var was = State;
        State = AutoHideState.Visible;
        return was switch
        {
            AutoHideState.Hidden => AutoHideAction.BeginReveal,
            AutoHideState.Hiding => AutoHideAction.ReverseHide,
            _ => AutoHideAction.None,
        };
    }

    private void Extend(TimeSpan from) => _deadline = Max(_deadline, from + Options.IdleTimeout);

    /// <summary>Conditions that hold the island visible whatever the clock says.</summary>
    private bool HardPrevents() =>
        _inputs.MusicPlaying || _inputs.PrayerPreview || _inputs.DialogOpen || _inputs.KeyboardMode || _inputs.PointerInside;

    /// <summary>An open Settings page holds the island only while someone is actually using it.</summary>
    private bool Prevents(TimeSpan now) =>
        HardPrevents() || (_inputs.SettingsOpen && now - _lastInteraction < Options.SettingsTimeout);

    /// <summary>A keep-visible condition that turned on and can bring a hidden island back (the pointer cannot: it is outside while hidden).</summary>
    private static bool Rising(AutoHideInputs a, AutoHideInputs b) =>
        (!a.MusicPlaying && b.MusicPlaying) || (!a.PrayerPreview && b.PrayerPreview) || (!a.SettingsOpen && b.SettingsOpen)
        || (!a.DialogOpen && b.DialogOpen) || (!a.KeyboardMode && b.KeyboardMode);

    private static bool Falling(AutoHideInputs a, AutoHideInputs b) =>
        (a.MusicPlaying && !b.MusicPlaying) || (a.PrayerPreview && !b.PrayerPreview) || (a.SettingsOpen && !b.SettingsOpen)
        || (a.DialogOpen && !b.DialogOpen) || (a.KeyboardMode && !b.KeyboardMode) || (a.PointerInside && !b.PointerInside);

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
