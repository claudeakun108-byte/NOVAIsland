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

    private static readonly Random Random = new();

    private Func<bool> _animate = () => false;

    /// <summary>Lets the lyrics strip animate its line changes, unless motion is reduced.</summary>
    public void Attach(IslandViewModel viewModel, Func<bool> animationsEnabled)
    {
        _animate = animationsEnabled;
        viewModel.Music.PropertyChanged += OnMusicChanged;
    }

    /// <summary>One step of the activity bars; called a few times a second only while media plays.</summary>
    public void StepEqualizer()
    {
        foreach (var bar in Equalizer.Children.OfType<System.Windows.Shapes.Rectangle>())
        {
            bar.Height = 4 + (Random.NextDouble() * 12);
        }
    }

    private void OnMusicChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Only a visible strip is worth animating; the line fades in and rises a few pixels.
        if (e.PropertyName != nameof(MusicViewModel.CurrentLine) || !LyricsStrip.IsVisible || !_animate())
        {
            return;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        NowHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        NowShift.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(5, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
    }
}
