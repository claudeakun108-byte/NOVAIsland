using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using NovaIsland.App.Animations;
using NovaIsland.Core.Island;

namespace NovaIsland.App.Views;

/// <summary>The island's visuals: it morphs between shapes and cross-fades pages. No Win32 behaviour here.</summary>
public partial class IslandView : UserControl
{
    private static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        "Progress", typeof(double), typeof(IslandView),
        new PropertyMetadata(1.0, (d, e) => ((IslandView)d).ApplyShape((double)e.NewValue)));

    private readonly Dictionary<IslandState, FrameworkElement> _pages;
    private IslandShape _from = IslandGeometry.For(IslandState.Compact);
    private IslandShape _to = IslandGeometry.For(IslandState.Compact);
    private IslandShape _current = IslandGeometry.For(IslandState.Compact);
    private IslandState _state = IslandState.Compact;

    public IslandView()
    {
        InitializeComponent();
        _pages = new()
        {
            [IslandState.Compact] = Compact,
            [IslandState.Home] = Home,
            [IslandState.Music] = Music,
            [IslandState.Lyrics] = Lyrics,
            [IslandState.Prayer] = Prayer,
            [IslandState.Settings] = SettingsPage,
            [IslandState.Notification] = Notice,
        };

        foreach (var (state, page) in _pages)
        {
            page.RenderTransform = new TranslateTransform();
            page.Visibility = state == _state ? Visibility.Visible : Visibility.Collapsed;
        }

        ApplyShape(1);
    }

    public FrameworkElement CurrentPage => _pages[_state];

    /// <summary>The island's rectangle in this view's own coordinates.</summary>
    public Rect IslandBounds => new(
        (IslandGeometry.HostWidth - _current.Width) / 2, IslandGeometry.TopMargin, _current.Width, _current.Height);

    public void Show(IslandState state, bool animate)
    {
        var previous = _state;
        _state = state;
        _from = _current;
        _to = IslandGeometry.For(state);

        BeginAnimation(ProgressProperty, null);
        if (animate)
        {
            SetValue(ProgressProperty, 0.0);
            var growing = _to.Width * _to.Height > _from.Width * _from.Height;
            BeginAnimation(ProgressProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(growing ? 520 : 320))
            {
                EasingFunction = growing ? new SpringEase() : new CubicEase { EasingMode = EasingMode.EaseOut },
            });
        }
        else
        {
            SetValue(ProgressProperty, 1.0);
            ApplyShape(1);
        }

        if (previous != state)
        {
            FadeOut(_pages[previous], animate);
        }

        FadeIn(_pages[state], animate);
    }

    public void SetBackdrop(ImageSource? image)
    {
        Backdrop.Source = image;
        Backdrop.Visibility = image is null ? Visibility.Collapsed : Visibility.Visible;
        Island.HasBackdrop = image is not null;
    }

    public void SetHover(bool hovering) => HoverLight.BeginAnimation(
        OpacityProperty, new DoubleAnimation(hovering ? 0.045 : 0, TimeSpan.FromMilliseconds(160)));

    private static void FadeIn(FrameworkElement page, bool animate)
    {
        var shift = (TranslateTransform)page.RenderTransform;
        page.BeginAnimation(OpacityProperty, null);
        shift.BeginAnimation(TranslateTransform.YProperty, null);
        page.Visibility = Visibility.Visible;
        page.IsHitTestVisible = true;
        if (!animate)
        {
            page.Opacity = 1;
            return;
        }

        page.Opacity = 0;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var delay = TimeSpan.FromMilliseconds(90);
        var length = TimeSpan.FromMilliseconds(240);
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(1, length) { BeginTime = delay, EasingFunction = ease });
        shift.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(10, 0, length) { BeginTime = delay, EasingFunction = ease });
    }

    private void FadeOut(FrameworkElement page, bool animate)
    {
        page.IsHitTestVisible = false;
        if (!animate)
        {
            page.BeginAnimation(OpacityProperty, null);
            page.Visibility = Visibility.Collapsed;
            return;
        }

        var animation = new DoubleAnimation(0, TimeSpan.FromMilliseconds(90));
        animation.Completed += (_, _) =>
        {
            if (page != CurrentPage)
            {
                page.Visibility = Visibility.Collapsed;
            }
        };
        page.BeginAnimation(OpacityProperty, animation);
    }

    private void ApplyShape(double progress)
    {
        _current = IslandGeometry.Lerp(_from, _to, progress);
        Island.Width = _current.Width;
        Island.Height = _current.Height;
        Island.Radius = _current.Radius;
        Backdrop.Clip = new RectangleGeometry(IslandBounds, _current.Radius, _current.Radius);
    }
}
