using System.ComponentModel;
using NovaIsland.Core.Settings;

namespace NovaIsland.Core.Island;

/// <summary>
/// Decides when the pointer opens or folds the island. It owns no timer: the window asks <see cref="NextDue"/>
/// when to wake up and calls <see cref="Tick"/>, so nothing runs while the pointer is away and the island is idle.
/// </summary>
public sealed class HoverBehavior : IDisposable
{
    /// <summary>A short pause so a pointer only crossing the top edge does not open the panel.</summary>
    public static readonly TimeSpan OpenIntent = TimeSpan.FromMilliseconds(120);

    private readonly IslandViewModel _island;
    private readonly Func<bool> _isHeld;
    private bool _inside;
    private DateTime? _expandAt;
    private DateTime? _collapseAt;

    /// <param name="isHeld">True while the user is busy elsewhere: keyboard mode, a dialog, a held mouse button.</param>
    public HoverBehavior(IslandViewModel island, Func<bool> isHeld)
    {
        _island = island;
        _isHeld = isHeld;
        _island.PropertyChanged += OnIslandChanged;
    }

    public bool PointerInside => _inside;

    /// <summary>When <see cref="Tick"/> next has something to do, or null when nothing is pending.</summary>
    public DateTime? NextDue => (_expandAt, _collapseAt) switch
    {
        (null, null) => null,
        (var a, null) => a,
        (null, var b) => b,
        (var a, var b) => a < b ? a : b,
    };

    public void PointerEntered(DateTime now)
    {
        _inside = true;
        _collapseAt = null;
        if (_island.Settings.HoverExpand && !_island.IsExpanded)
        {
            _expandAt = now + OpenIntent;
        }
    }

    public void PointerLeft(DateTime now)
    {
        _inside = false;
        _expandAt = null;
        ScheduleCollapse(now);
    }

    /// <summary>Any use of the panel keeps it open a little longer when the pointer is already away.</summary>
    public void Interacted(DateTime now)
    {
        if (_collapseAt is not null)
        {
            ScheduleCollapse(now);
        }
    }

    public void Tick(DateTime now)
    {
        if (_expandAt is { } open && now >= open)
        {
            _expandAt = null;
            if (_inside && _island.Settings.HoverExpand && !_island.IsExpanded)
            {
                // A song in progress opens on the music page, anything else on Home.
                (_island.Music.IsLive ? _island.ShowMusicCommand : _island.OpenCommand).Execute(null);
            }
        }

        if (_collapseAt is { } fold && now >= fold)
        {
            _collapseAt = null;
            if (_inside || !_island.IsExpanded || !_island.Settings.AutoCollapse)
            {
                return;
            }

            if (IsHeld())
            {
                ScheduleCollapse(now);
                return;
            }

            _island.CollapseCommand.Execute(null);
        }
    }

    public void Dispose() => _island.PropertyChanged -= OnIslandChanged;

    private bool IsHeld() => _isHeld() || _island.State is IslandState.Settings or IslandState.Lyrics;

    private void ScheduleCollapse(DateTime now)
    {
        _collapseAt = _island.IsExpanded && _island.Settings.AutoCollapse && !_inside
            ? now + TimeSpan.FromSeconds(_island.Settings.AutoCollapseDelay)
            : null;
    }

    private void OnIslandChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(IslandViewModel.IsExpanded))
        {
            return;
        }

        if (!_island.IsExpanded)
        {
            // Closed by a click, the keyboard or Esc: nothing left to fold.
            _collapseAt = null;
        }
        else
        {
            // Opened by a click, the keyboard or the pointer. A panel the pointer never visited is not folded:
            // folding starts when the pointer leaves it.
            _expandAt = null;
        }
    }
}
