using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NovaIsland.App.Animations;
using NovaIsland.App.Native;
using NovaIsland.App.Services;
using NovaIsland.Core.Island;
using NovaIsland.Core.Logging;

namespace NovaIsland.App;

/// <summary>
/// A fixed-size transparent window; only the island inside it animates. Fully transparent pixels of a
/// layered window let clicks through to whatever is underneath.
/// </summary>
public partial class IslandWindow : Window
{
    private static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        "Progress", typeof(double), typeof(IslandWindow),
        new PropertyMetadata(0.0, (d, e) => ((IslandWindow)d).ApplyProgress((double)e.NewValue)));

    private readonly IslandViewModel _viewModel;
    private readonly FileLogger _log;
    private readonly DispatcherTimer _clock = new();
    private readonly OutsideClickWatcher _outsideClick;
    private FullScreenWatcher? _fullScreen;
    private HwndSource? _source;
    private string? _monitorDevice;

    public IslandWindow(IslandViewModel viewModel, FileLogger log)
    {
        _viewModel = viewModel;
        _log = log;
        InitializeComponent();
        DataContext = viewModel;
        Width = IslandGeometry.HostWidth;
        Height = IslandGeometry.HostHeight;
        ApplyProgress(0);

        _outsideClick = new OutsideClickWatcher(OnGlobalMouseDown);
        _clock.Tick += (_, _) => RefreshClock();
        _viewModel.PropertyChanged += OnViewModelChanged;

        CompactLayer.MouseLeftButtonUp += (_, _) => _viewModel.ExpandCommand.Execute(null);
        Island.MouseEnter += (_, _) => AnimateHover(_viewModel.IsExpanded ? 1.0 : 1.04);
        Island.MouseLeave += (_, _) => AnimateHover(1.0);
        DisplayButton.Click += (_, _) => MoveToNextMonitor();
        QuitButton.Click += (_, _) => Close();
    }

    private static bool AnimationsEnabled =>
        SystemParameters.ClientAreaAnimation && (RenderCapability.Tier >> 16) > 0;

    /// <summary>Called when the user launches the app a second time.</summary>
    public void Reveal()
    {
        Visibility = Visibility.Visible;
        Reposition();
        _viewModel.ExpandCommand.Execute(null);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;

        // Stay out of Alt+Tab and never take keyboard focus from the app the user is working in.
        var style = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GwlExStyle).ToInt64();
        style |= NativeMethods.WsExToolWindow | NativeMethods.WsExNoActivate;
        NativeMethods.SetWindowLongPtr(handle, NativeMethods.GwlExStyle, new IntPtr(style));

        _source = HwndSource.FromHwnd(handle);
        _source.AddHook(WndProc);
        _fullScreen = new FullScreenWatcher(handle, OnFullScreenChanged);
        NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;

        ApplyTransparencyPreference();
        RefreshClock();
        RefreshStatus();
        Reposition();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        // Windows applies its own suggested bounds first; re-centre afterwards.
        Dispatcher.BeginInvoke(Reposition, DispatcherPriority.Background);
    }

    protected override void OnClosed(EventArgs e)
    {
        _clock.Stop();
        _outsideClick.Dispose();
        _fullScreen?.Dispose();
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
        _source?.RemoveHook(WndProc);
        _viewModel.PropertyChanged -= OnViewModelChanged;
        base.OnClosed(e);
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        _fullScreen?.HandleMessage(message, wParam, lParam);

        switch (message)
        {
            case NativeMethods.WmMouseActivate:
                handled = true;
                return new IntPtr(NativeMethods.MaNoActivate);
            case NativeMethods.WmDisplayChange:
            case NativeMethods.WmSettingChange:
                Dispatcher.BeginInvoke(OnEnvironmentChanged, DispatcherPriority.Background);
                break;
            case NativeMethods.WmTimeChange:
            case NativeMethods.WmPowerBroadcast:
                // Covers clock changes, resume from sleep and power source or battery changes.
                Dispatcher.BeginInvoke(OnPowerOrTimeChanged, DispatcherPriority.Background);
                break;
        }

        return IntPtr.Zero;
    }

    private void OnEnvironmentChanged()
    {
        ApplyTransparencyPreference();
        Reposition();
    }

    private void OnPowerOrTimeChanged()
    {
        TimeZoneInfo.ClearCachedData();
        RefreshClock();
        RefreshStatus();
    }

    private void OnNetworkChanged(object? sender, NetworkAvailabilityEventArgs e) =>
        Dispatcher.BeginInvoke(() => _viewModel.Status.UpdateNetwork(e.IsAvailable));

    private void RefreshClock()
    {
        var now = DateTime.Now;
        _viewModel.UpdateClock(now);
        _clock.Stop();
        _clock.Interval = IslandViewModel.UntilNextMinute(now);
        _clock.Start();
    }

    private void RefreshStatus()
    {
        var (percent, pluggedIn) = SystemStatus.ReadPower();
        _viewModel.Status.UpdatePower(percent, pluggedIn);
        _viewModel.Status.UpdateNetwork(SystemStatus.NetworkAvailable());
    }

    private void ApplyTransparencyPreference() =>
        Island.IsOpaque = SystemParameters.HighContrast || !SystemStatus.TransparencyEnabled();

    private void Reposition()
    {
        if (_source is null)
        {
            return;
        }

        var monitors = Monitors.All();
        _viewModel.HasMultipleDisplays = monitors.Count > 1;
        DisplayButton.Visibility = monitors.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (monitors.Count == 0)
        {
            return;
        }

        var monitor = monitors.FirstOrDefault(m => m.Device == _monitorDevice) ?? monitors[0];
        var bounds = Placement.TopCenter(monitor.WorkArea, Width, Height, monitor.Dpi);
        NativeMethods.SetWindowPos(_source.Handle, NativeMethods.HwndTopMost,
            bounds.Left, bounds.Top, bounds.Width, bounds.Height, NativeMethods.SwpNoActivate);
    }

    private void MoveToNextMonitor()
    {
        var monitors = Monitors.All();
        if (monitors.Count < 2)
        {
            return;
        }

        var current = monitors.ToList().FindIndex(m => m.Device == _monitorDevice);
        _monitorDevice = monitors[Placement.NextIndex(Math.Max(current, 0), monitors.Count)].Device;
        Reposition();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(IslandViewModel.IsExpanded))
        {
            return;
        }

        var expanded = _viewModel.IsExpanded;
        if (expanded)
        {
            RefreshStatus();
            AnimateHover(1.0);
            if (!_outsideClick.Start())
            {
                _log.Error("Mouse hook unavailable; outside clicks will not close the panel");
            }
        }
        else
        {
            _outsideClick.Stop();
        }

        _log.Info(expanded ? "Island expanded" : "Island collapsed");
        AnimateProgress(expanded ? 1 : 0);
    }

    private void AnimateProgress(double target)
    {
        if (!AnimationsEnabled)
        {
            BeginAnimation(ProgressProperty, null);
            SetValue(ProgressProperty, target);
            return;
        }

        // No "From": a reversal mid-flight continues from the current value.
        var expanding = target > 0;
        var animation = new DoubleAnimation(target, TimeSpan.FromMilliseconds(expanding ? 520 : 280))
        {
            EasingFunction = expanding ? new SpringEase() : new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        BeginAnimation(ProgressProperty, animation);
    }

    private void AnimateHover(double scale)
    {
        var duration = TimeSpan.FromMilliseconds(AnimationsEnabled ? 140 : 0);
        var animation = new DoubleAnimation(scale, duration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        HoverScale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        HoverScale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    private void ApplyProgress(double progress)
    {
        var shape = IslandGeometry.At(progress);
        Island.Width = shape.Width;
        Island.Height = shape.Height;
        Island.Radius = shape.Radius;

        Fade(CompactLayer, IslandGeometry.CompactOpacity(progress));
        Fade(PanelLayer, IslandGeometry.PanelOpacity(progress));
        var lift = (1 - IslandGeometry.PanelOpacity(progress)) * 6;
        PanelLayer.RenderTransform = new TranslateTransform(0, lift);
    }

    private static void Fade(UIElement element, double opacity)
    {
        element.Opacity = opacity;
        element.Visibility = opacity > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnGlobalMouseDown(int x, int y)
    {
        if (!IsVisible)
        {
            return;
        }

        var topLeft = Island.PointToScreen(new System.Windows.Point(0, 0));
        var bottomRight = Island.PointToScreen(new System.Windows.Point(Island.ActualWidth, Island.ActualHeight));
        if (x < topLeft.X || x >= bottomRight.X || y < topLeft.Y || y >= bottomRight.Y)
        {
            // Leave the hook callback quickly; collapse on the next dispatcher turn.
            Dispatcher.BeginInvoke(() => _viewModel.CollapseCommand.Execute(null));
        }
    }

    private void OnFullScreenChanged(bool active)
    {
        // Only react when the full-screen window shares the island's monitor.
        if (active && _source is not null
            && NativeMethods.MonitorFromWindow(NativeMethods.GetForegroundWindow(), NativeMethods.MonitorDefaultToNearest)
               != NativeMethods.MonitorFromWindow(_source.Handle, NativeMethods.MonitorDefaultToNearest))
        {
            return;
        }

        if (active)
        {
            _viewModel.CollapseCommand.Execute(null);
        }

        Visibility = active ? Visibility.Hidden : Visibility.Visible;
        _log.Info(active ? "Hidden for a full-screen app" : "Shown again");
    }
}
