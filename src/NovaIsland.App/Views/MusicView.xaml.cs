using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using NovaIsland.Core.Island;
using NovaIsland.Core.Music;

namespace NovaIsland.App.Views;

public partial class MusicView : UserControl
{
    public MusicView() => InitializeComponent();

    private Func<bool> _animate = () => false;

    /// <summary>The artwork settles in when the song changes, unless motion is reduced.</summary>
    public void Attach(IslandViewModel viewModel, Func<bool> animationsEnabled)
    {
        _animate = animationsEnabled;
        viewModel.Music.PropertyChanged += OnMusicChanged;
    }

    private void OnMusicChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MusicViewModel.CurrentLine) && PanelLyric.IsVisible && _animate())
        {
            PanelLyric.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            return;
        }

        if (e.PropertyName is not (nameof(MusicViewModel.Artwork) or nameof(MusicViewModel.Title)) || !IsVisible || !_animate())
        {
            return;
        }

        var settle = new CubicEase { EasingMode = EasingMode.EaseOut };
        ArtHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0.45, 1, TimeSpan.FromMilliseconds(280)) { EasingFunction = settle });
        ArtScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, new DoubleAnimation(0.93, 1, TimeSpan.FromMilliseconds(340)) { EasingFunction = settle });
        ArtScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, new DoubleAnimation(0.93, 1, TimeSpan.FromMilliseconds(340)) { EasingFunction = settle });
    }
}
