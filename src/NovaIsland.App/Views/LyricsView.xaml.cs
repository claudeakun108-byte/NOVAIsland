using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using NovaIsland.Core.Island;
using NovaIsland.Core.Music;

namespace NovaIsland.App.Views;

public partial class LyricsView : UserControl
{
    public LyricsView() => InitializeComponent();

    /// <summary>Slides and fades the three lines when the active line changes.</summary>
    public void Attach(IslandViewModel viewModel, Func<bool> animationsEnabled)
    {
        viewModel.Music.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(MusicViewModel.CurrentIndex) || !IsVisible || !animationsEnabled())
            {
                return;
            }

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var duration = TimeSpan.FromMilliseconds(260);
            LineShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, duration) { EasingFunction = ease });
            Lines.BeginAnimation(OpacityProperty, new DoubleAnimation(0.3, 1, duration) { EasingFunction = ease });
        };
    }
}
