using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using NovaIsland.Core.Island;
using NovaIsland.Core.Music;

namespace NovaIsland.App.Views;

public partial class HomeView : UserControl
{
    private Func<bool> _animate = () => false;

    public HomeView() => InitializeComponent();

    public void Attach(IslandViewModel viewModel, Func<bool> animationsEnabled)
    {
        _animate = animationsEnabled;
        viewModel.Music.PropertyChanged += OnMusicChanged;
    }

    private void OnMusicChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The preview line fades in when the lyric advances; nothing runs while it is hidden or idle.
        if (e.PropertyName != nameof(MusicViewModel.CurrentLine) || !HomeLyric.IsVisible || !_animate())
        {
            return;
        }

        HomeLyric.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
}
