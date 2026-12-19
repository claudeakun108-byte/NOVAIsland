using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using NovaIsland.App.Animations;
using NovaIsland.App.Theming;
using NovaIsland.App.Controls;
using NovaIsland.Core.Island;
using NovaIsland.Core.Music;
using NovaIsland.Core.Settings;
using NovaIsland.Core.Theming;

namespace NovaIsland.App.Views;

/// <summary>The island's visuals: shape morphing, page transitions, navigation and theme. No Win32 here.</summary>
public partial class IslandView : UserControl
{
    private const double EdgeMargin = 16;
    private const double HeaderHeight = IslandGeometry.HeaderHeight;
    private const double NavItemWidth = 78; // (396 - padding) / 5 = 78

    private static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        "Progress", typeof(double), typeof(IslandView),
        new PropertyMetadata(1.0, (d, e) => ((IslandView)d).ApplyShape((double)e.NewValue)));

    private readonly Dictionary<IslandState, FrameworkElement> _pages;
    private IslandShape _from = IslandGeometry.For(IslandState.Compact);
    private IslandShape _to = IslandGeometry.For(IslandState.Compact);
    private IslandShape _current = IslandGeometry.For(IslandState.Compact);
    private IslandState _state = IslandState.Compact;
    private IslandViewModel? _viewModel;
    private Func<MotionProfile> _motion = () => MotionProfile.Still;
    private Theme _theme;
    private double _topInset = IslandGeometry.TopMargin;
    private bool _hovering;
    private bool _pressed;

    public IslandView()
    {
        InitializeComponent();
        Width = IslandGeometry.HostWidth;
        Height = IslandGeometry.HostHeight;
        _theme = new AppSettings().ResolveTheme(BackdropInfo.Unknown);
        foreach (var preset in ThemeBuilder.Presets)
        {
            SetPictureResource("Scene." + preset.Name, Scenes.Get(preset.Name));
        }

        Indicator.Width = NavItemWidth;
        Indicator.Height = 30;
        _pages = new()
        {
            [IslandState.Compact] = Compact,
            [IslandState.Home] = Home,
            [IslandState.Music] = Music,
            [IslandState.Lyrics] = Lyrics,
            [IslandState.Prayer] = Prayer,
            [IslandState.System] = SystemPage,
            [IslandState.Performance] = PerformancePage,
            [IslandState.Settings] = SettingsPage,
            [IslandState.Notification] = Notice,
        };

        foreach (var (state, page) in _pages)
        {
            page.RenderTransform = new TranslateTransform();
            page.Visibility = state == _state ? Visibility.Visible : Visibility.Collapsed;
        }

        Header.Visibility = Visibility.Collapsed;

        Island.MouseEnter += (_, _) => SetPointer(hovering: true, pressed: false);
        Island.MouseLeave += (_, _) => SetPointer(hovering: false, pressed: false);
        Island.PreviewMouseLeftButtonDown += (_, _) => SetPointer(_hovering, pressed: true);
        Island.PreviewMouseLeftButtonUp += (_, _) => SetPointer(_hovering, pressed: false);
    }

    public FrameworkElement CurrentPage => _pages[_state];

    /// <summary>The island's rectangle in this view's own coordinates.</summary>
    public Rect IslandBounds
    {
        get
        {
            var left = Island.HorizontalAlignment switch
            {
                HorizontalAlignment.Left => EdgeMargin,
                HorizontalAlignment.Right => IslandGeometry.HostWidth - EdgeMargin - _current.Width,
                _ => (IslandGeometry.HostWidth - _current.Width) / 2,
            };
            return new(left, _topInset, _current.Width, _current.Height);
        }
    }

    /// <summary>Connects the view model. <paramref name="motion"/> is asked before every animation.</summary>
    public void Attach(IslandViewModel viewModel, Func<MotionProfile> motion)
    {
        _viewModel = viewModel;
        _motion = motion;
        DataContext = viewModel;
        viewModel.Music.PropertyChanged += OnMusicChanged;
        Lyrics.Attach(viewModel, () => !_motion().Reduced);
        Compact.Attach(viewModel, () => !_motion().Reduced);
        Music.Attach(viewModel, () => !_motion().Reduced);
        Home.Attach(viewModel, () => !_motion().Reduced);
        ApplyMedia();
        Show(viewModel.State, animate: false);
    }

    public void ApplyTheme(Theme theme)
    {
        _theme = theme;
        ThemeEngine.Apply(Resources, theme);
        ApplyMedia();
    }

    /// <summary>The picture shown as the current background in the settings preview.</summary>
    public void SetPreview(ImageSource? image) => SetPictureResource("Backdrop.Preview", image);

    /// <summary>The chosen-but-not-applied picture.</summary>
    public void SetImagePreview(ImageSource? image) => SetPictureResource("Image.Preview", image);

    private void SetPictureResource(string key, ImageSource? image)
    {
        if (image is null)
        {
            Resources.Remove(key);
            return;
        }

        var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        Resources[key] = brush;
    }

    /// <summary>Distance of the island's top edge from the top of the host window, as laid out.</summary>
    public double IslandTop => Island.TranslatePoint(new Point(0, 0), this).Y;

    public string Describe() =>
        $"margin {Island.Margin.Top}, island {Island.ActualWidth:0}x{Island.ActualHeight:0} top {IslandTop:0.#}, compact {Compact.ActualHeight:0} top {Compact.TranslatePoint(new Point(0, 0), this).Y:0.#}, attached {Island.IsAttached}, scale {StageScale.ScaleY:0.###}";

    /// <summary>Places the island inside the host window: side, and the gap to the top edge.</summary>
    public void SetPosition(IslandPosition position, double verticalOffset)
    {
        _topInset = Placement.TopInset(position, verticalOffset);
        Island.IsAttached = Placement.IsAttached(position, verticalOffset);
        Island.HorizontalAlignment = position switch
        {
            IslandPosition.Left => HorizontalAlignment.Left,
            IslandPosition.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center,
        };
        Island.Margin = new Thickness(
            position == IslandPosition.Left ? EdgeMargin : 0, _topInset,
            position == IslandPosition.Right ? EdgeMargin : 0, 0);
        ApplyShape((double)GetValue(ProgressProperty));
    }

    /// <summary>Shows a state, or reshapes the current one when settings or activity changed.</summary>
    public void Show(IslandState state, bool animate)
    {
        var previous = _state;
        _state = state;
        var motion = _motion();
        var morph = animate && !motion.Reduced;

        _from = _current;
        _to = _viewModel is null
            ? IslandGeometry.For(state)
            : IslandGeometry.For(state, _viewModel.Activity, _viewModel.Settings.CompactScale,
                _viewModel.Settings.ExpandedWidth, _viewModel.LyricsStripHeight, _viewModel.Metrics);

        var expanded = state is not (IslandState.Compact or IslandState.Notification);
        var page = _pages[state];
        page.Width = _to.Width;
        page.Height = expanded ? _to.Height - HeaderHeight : _to.Height;
        page.Margin = new Thickness(0, expanded ? HeaderHeight : 0, 0, 0);

        BeginAnimation(ProgressProperty, null);
        if (morph)
        {
            SetValue(ProgressProperty, 0.0);
            var growing = _to.Width * _to.Height >= _from.Width * _from.Height;
            BeginAnimation(ProgressProperty, new DoubleAnimation(0, 1, motion.Time(growing ? 540 : 340))
            {
                EasingFunction = growing ? new SpringEase { Bounce = motion.Bounce } : MotionProfile.Out(),
            });
        }
        else
        {
            SetValue(ProgressProperty, 1.0);
            ApplyShape(1);
        }

        MediaWash.Visibility = state is IslandState.Music or IslandState.Lyrics ? Visibility.Visible : Visibility.Collapsed;
        UpdateChrome(previous, state, animate, motion);

        if (previous != state)
        {
            FadeOut(_pages[previous], animate, motion);
            FadeIn(page, animate, motion, previous);
        }
        else if (page.Visibility != Visibility.Visible)
        {
            page.Visibility = Visibility.Visible;
        }

        SetPointer(_hovering, pressed: false);
    }

    public void SetBackdrop(ImageSource? image)
    {
        Backdrop.Source = image;
        Backdrop.Visibility = image is null ? Visibility.Collapsed : Visibility.Visible;
        Island.HasBackdrop = image is not null;
    }

    private static int NavIndex(IslandState state) => state switch
    {
        IslandState.Home => 0,
        IslandState.Music or IslandState.Lyrics => 1,
        IslandState.Prayer => 2,
        IslandState.System or IslandState.Performance => 3,
        IslandState.Settings => 4,
        _ => -1,
    };

    private void UpdateChrome(IslandState previous, IslandState state, bool animate, MotionProfile motion)
    {
        var index = NavIndex(state);
        var wasOpen = NavIndex(previous) >= 0;
        if (index < 0)
        {
            Header.Visibility = Visibility.Collapsed;
            return;
        }

        Header.Visibility = Visibility.Visible;
        ((RadioButton)NavItems.Children[index]).IsChecked = true;

        var target = index * NavItemWidth;
        IndicatorShift.BeginAnimation(TranslateTransform.XProperty, null);
        if (animate && wasOpen && !motion.Reduced)
        {
            var from = IndicatorShift.X;
            IndicatorShift.X = target;
            IndicatorShift.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(from, target, motion.Time(380))
                {
                    EasingFunction = new SpringEase { Bounce = motion.Bounce * 0.6 },
                    FillBehavior = FillBehavior.Stop,
                });
        }
        else
        {
            IndicatorShift.X = target;
        }

        if (animate && !wasOpen)
        {
            Header.RenderTransform ??= new TranslateTransform();
            Enter(Header, motion, delay: 120, x: 0, y: motion.Reduced ? 0 : -8);
        }
    }

    private void FadeIn(FrameworkElement page, bool animate, MotionProfile motion, IslandState previous)
    {
        var shift = (TranslateTransform)page.RenderTransform;
        page.BeginAnimation(OpacityProperty, null);
        shift.BeginAnimation(TranslateTransform.XProperty, null);
        shift.BeginAnimation(TranslateTransform.YProperty, null);
        page.Visibility = Visibility.Visible;
        page.IsHitTestVisible = true;
        page.Opacity = 1;
        if (!animate)
        {
            return;
        }

        if (motion.Reduced)
        {
            Enter(page, motion, delay: 0, x: 0, y: 0);
            return;
        }

        var from = NavIndex(previous);
        var to = NavIndex(_state);
        if (from >= 0 && to >= 0)
        {
            // Between pages: slide from the side the navigation moved towards.
            var direction = to > from || _state == IslandState.Lyrics ? 1 : -1;
            Enter(page, motion, delay: 60, x: 22 * direction, y: 0);
            return;
        }

        Enter(page, motion, delay: 60, x: 0, y: 8);

        // Opening: the sections of the page settle one after another.
        if (to >= 0 && page is UserControl { Content: Panel panel })
        {
            var order = 0;
            foreach (FrameworkElement child in panel.Children)
            {
                if (child.RenderTransform is not (TranslateTransform or MatrixTransform))
                {
                    continue;
                }

                if (child.RenderTransform is not TranslateTransform)
                {
                    child.RenderTransform = new TranslateTransform();
                }

                Enter(child, motion, delay: 100 + (55 * Math.Min(order++, 4)), x: 0, y: 14);
            }
        }
    }

    /// <summary>Fades an element in from an offset. It ends on its own values, so nothing stays overridden.</summary>
    private static void Enter(FrameworkElement element, MotionProfile motion, double delay, double x, double y)
    {
        element.BeginAnimation(OpacityProperty, null);
        var start = motion.Time(motion.Reduced ? 0 : delay);
        var end = start + motion.Time(motion.Reduced ? 120 : 260);

        element.BeginAnimation(OpacityProperty, Frames(0, element.Opacity, start, end));
        if (element.RenderTransform is TranslateTransform shift)
        {
            shift.BeginAnimation(TranslateTransform.XProperty, x == 0 ? null : Frames(x, 0, start, end));
            shift.BeginAnimation(TranslateTransform.YProperty, y == 0 ? null : Frames(y, 0, start, end));
        }
        else if (x != 0 || y != 0)
        {
            var created = new TranslateTransform();
            element.RenderTransform = created;
            created.BeginAnimation(TranslateTransform.XProperty, x == 0 ? null : Frames(x, 0, start, end));
            created.BeginAnimation(TranslateTransform.YProperty, y == 0 ? null : Frames(y, 0, start, end));
        }
    }

    private static DoubleAnimationUsingKeyFrames Frames(double from, double to, TimeSpan start, TimeSpan end)
    {
        var animation = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(start)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(end), MotionProfile.Out()));
        return animation;
    }

    private void FadeOut(FrameworkElement page, bool animate, MotionProfile motion)
    {
        page.IsHitTestVisible = false;
        if (!animate)
        {
            page.BeginAnimation(OpacityProperty, null);
            page.Visibility = Visibility.Collapsed;
            return;
        }

        var animation = new DoubleAnimation(0, motion.Time(90));
        animation.Completed += (_, _) =>
        {
            if (page != CurrentPage)
            {
                page.Visibility = Visibility.Collapsed;
            }
        };
        page.BeginAnimation(OpacityProperty, animation);
    }

    /// <summary>The pill swells a little under the pointer and gives way when pressed.</summary>
    private void SetPointer(bool hovering, bool pressed)
    {
        _hovering = hovering;
        _pressed = pressed;
        var motion = _motion();
        var compact = _state == IslandState.Compact;
        var scale = !compact || motion.Reduced ? 1 : _pressed ? 0.965 : _hovering ? 1.025 : 1;
        var animation = new DoubleAnimation(scale, motion.Time(_pressed ? 90 : 180)) { EasingFunction = MotionProfile.Out() };
        StageScale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        StageScale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
        HoverLight.BeginAnimation(OpacityProperty,
            new DoubleAnimation(compact && _hovering ? (_pressed ? 0.08 : 0.045) : 0, motion.Time(160)));
    }

    private void OnMusicChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MusicViewModel.TrackIndex) or nameof(MusicViewModel.IsPreview)
            or nameof(MusicViewModel.Artwork) or nameof(MusicViewModel.IsLive))
        {
            ApplyMedia();
        }
    }

    /// <summary>The artwork, and the colour taken from it for the media views.</summary>
    private void ApplyMedia()
    {
        Rgb? colour = null;
        if (_viewModel?.Music.IsPreview == true)
        {
            var art = SampleArtwork.Get(_viewModel.Music.TrackIndex);
            colour = PaletteExtractor.Dominant(Wallpaper.Pixels(art).Pixels);
            var brush = new ImageBrush(art) { Stretch = Stretch.UniformToFill };
            brush.Freeze();
            Resources["Music.Artwork"] = brush;
        }
        else if (_viewModel?.Music is { IsLive: true, Artwork: BitmapSource live })
        {
            colour = PaletteExtractor.Dominant(Wallpaper.Pixels(live).Pixels);
            var brush = new ImageBrush(live) { Stretch = Stretch.UniformToFill };
            brush.Freeze();
            Resources["Music.Artwork"] = brush;
        }
        else
        {
            Resources.Remove("Music.Artwork");
        }

        ThemeEngine.ApplyMedia(Resources, _theme, colour);
    }

    private void ApplyShape(double progress)
    {
        _current = IslandGeometry.Lerp(_from, _to, progress);
        Island.Width = _current.Width;
        Island.Height = _current.Height;
        Island.Radius = _current.Radius;
        var bounds = IslandBounds;
        Backdrop.Clip = GlassSurface.RoundedRectangle(bounds, Island.Corners);
        StageScale.CenterX = bounds.Left + (bounds.Width / 2);
        // Attached to the edge: grow downwards only, so it never lifts off the bezel.
        StageScale.CenterY = Island.IsAttached ? bounds.Top : bounds.Top + (bounds.Height / 2);
    }
}
