using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using NovaIsland.Core.Island;
using NovaIsland.Core.Music;

namespace NovaIsland.App.Views;

public partial class CompactView : UserControl
{
    public CompactView() => InitializeComponent();

    private readonly double[] _levels = new double[4];

    private Func<bool> _animate = () => false;
    private IslandViewModel? _viewModel;
    private MinimalMode _lastMode;
    private string _lastText = "";

    /// <summary>Lets the lyrics strip animate its line changes, unless motion is reduced.</summary>
    public void Attach(IslandViewModel viewModel, Func<bool> animationsEnabled)
    {
        _animate = animationsEnabled;
        viewModel.Music.PropertyChanged += OnMusicChanged;
        _viewModel = viewModel;
        viewModel.PropertyChanged += OnViewModelChanged;
        IsVisibleChanged += (_, _) => UpdateDots();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(IslandViewModel.Minimal) || _viewModel is not { } vm)
        {
            return;
        }

        var display = vm.Minimal;
        var changed = display.Mode != _lastMode || display.Text != _lastText;
        _lastMode = display.Mode;
        _lastText = display.Text;
        UpdateDots();

        // The text is already replaced; the new line fades in. Reduced motion shows it at once.
        if (changed && MinimalHost.IsVisible && _animate() && display.Mode is MinimalMode.Line or MinimalMode.Title or MinimalMode.Status)
        {
            var seconds = Math.Clamp(vm.Settings.LyricsTransition, 0.1, 0.6);
            MinimalLine.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(seconds))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            });
        }
    }

    /// <summary>The dots breathe only while they are on screen and motion is allowed; nothing runs otherwise.</summary>
    private void UpdateDots()
    {
        var searching = _viewModel is { } vm && vm.Minimal.Mode == MinimalMode.Searching && MinimalHost.IsVisible;
        if (searching && _animate())
        {
            MinimalDots.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(900))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            });
        }
        else
        {
            MinimalDots.BeginAnimation(OpacityProperty, null);
            MinimalDots.Opacity = 1;
        }
    }

    public void ResetLevels()
    {
        Array.Clear(_levels);
        foreach (var bar in Equalizer.Children.OfType<System.Windows.Shapes.Rectangle>())
        {
            bar.Height = 3;
        }
    }

    /// <summary>
    /// Draws the bars from the real output level (0-1). Each bar shows the level a moment ago, so the row reads
    /// as a short history of loudness. A level below zero (no audio device) or silence leaves the bars flat.
    /// </summary>
    public void SetLevel(double level)
    {
        for (var i = 0; i < _levels.Length - 1; i++)
        {
            _levels[i] = _levels[i + 1];
        }

        _levels[^1] = Math.Clamp(level, 0, 1);
        var index = 0;
        foreach (var bar in Equalizer.Children.OfType<System.Windows.Shapes.Rectangle>())
        {
            bar.Height = 3 + (14 * Math.Sqrt(_levels[index++]));
        }
    }

    private void OnMusicChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MusicViewModel.Artwork) or nameof(MusicViewModel.Title) && IsVisible && _animate())
        {
            // A new song: the artwork settles in from slightly smaller.
            var settle = new CubicEase { EasingMode = EasingMode.EaseOut };
            ArtHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = settle });
            ArtScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, new DoubleAnimation(0.86, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = settle });
            ArtScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, new DoubleAnimation(0.86, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = settle });
            return;
        }

        // Only a visible strip is worth animating; the line fades in and rises a few pixels.
        if (e.PropertyName != nameof(MusicViewModel.CurrentLine) || !(LyricsStrip.IsVisible || InsideLyrics.IsVisible) || !_animate())
        {
            return;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var target = InsideLyrics.IsVisible ? (UIElement)InsideLine : NowHost;
        target.BeginAnimation(OpacityProperty, new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        if (target == NowHost)
        {
            NowShift.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
                new DoubleAnimation(5, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        }
    }
}
