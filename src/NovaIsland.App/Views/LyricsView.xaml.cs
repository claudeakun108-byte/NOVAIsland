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

    private const double RowHeight = 38;
    private const double ViewportHeight = 152;

    private IslandViewModel? _viewModel;
    private Func<bool> _animate = () => false;

    /// <summary>Keeps the active line in the middle, scrolling there when motion is allowed.</summary>
    public void Attach(IslandViewModel viewModel, Func<bool> animationsEnabled)
    {
        _viewModel = viewModel;
        _animate = animationsEnabled;
        viewModel.Music.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MusicViewModel.CurrentIndex))
            {
                ScrollToCurrent(IsVisible && _animate());
            }
        };
        ScrollToCurrent(false);
    }

    private void ScrollToCurrent(bool animate)
    {
        var index = Math.Max(0, _viewModel?.Music.CurrentIndex ?? 0);
        var target = ((ViewportHeight - RowHeight) / 2) - (index * RowHeight);
        if (!animate)
        {
            Scroll.BeginAnimation(TranslateTransform.YProperty, null);
            Scroll.Y = target;
            return;
        }

        Scroll.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(360))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
        });
    }

    private void OnLineClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: LyricRow row })
        {
            _viewModel?.Music.Seek(row.Start);
        }
    }
}
