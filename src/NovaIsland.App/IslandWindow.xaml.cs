using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using NovaIsland.App.Controls;
using NovaIsland.App.Native;
using NovaIsland.App.Services;
using NovaIsland.Core.Island;
using NovaIsland.Core.Logging;
using NovaIsland.Core.Music;
using NovaIsland.Core.Prayer;
using NovaIsland.Core.Settings;

namespace NovaIsland.App;

/// <summary>
/// Win32 behaviour around the island: placement, focus, hotkey, timers and system events. The window has a
/// fixed size and fully transparent pixels let clicks through to whatever is underneath.
/// </summary>
public partial class IslandWindow : Window
{
    private const int HotKeyId = 1;

    private readonly IslandViewModel _viewModel;
    private readonly SettingsStore _store;
    private readonly FileLogger _log;
    private readonly DispatcherTimer _clock = new();
    private readonly DispatcherTimer _ticker = new();
    private readonly DispatcherTimer _noticeTimer = new() { Interval = TimeSpan.FromSeconds(4.5) };
    private readonly OutsideClickWatcher _outsideClick;
    private readonly CpuMeter _cpu = new();
    private FullScreenWatcher? _fullScreen;
    private LiveBackdrop? _backdrop;
    private HwndSource? _source;
    private string? _monitorDevice;
    private IntPtr _previousForeground;
    private bool _keyboardMode;
    private bool _wasExpanded;

    public IslandWindow(IslandViewModel viewModel, SettingsStore store, FileLogger log)
    {
        _viewModel = viewModel;
        _store = store;
        _log = log;
        InitializeComponent();
        DataContext = viewModel;
        Width = IslandGeometry.HostWidth;
        Height = IslandGeometry.HostHeight;
        View.Lyrics.Attach(viewModel, () => AnimationsEnabled);

        _outsideClick = new OutsideClickWatcher(OnGlobalMouseDown);
        _clock.Tick += (_, _) => RefreshClock();
        _ticker.Tick += (_, _) => OnTick();
        _noticeTimer.Tick += (_, _) => _viewModel.DismissNotice();

        _viewModel.PropertyChanged += OnViewModelChanged;
        _viewModel.Music.PropertyChanged += OnModuleChanged;
        _viewModel.Prayer.PropertyChanged += OnModuleChanged;
        _viewModel.Settings.PropertyChanged += OnSettingChanged;

        View.Island.MouseEnter += (_, _) =>
        {
            View.SetHover(true);
            _noticeTimer.Stop();
        };
        View.Island.MouseLeave += (_, _) =>
        {
            View.SetHover(false);
            if (_viewModel.State == IslandState.Notification)
            {
                _noticeTimer.Start();
            }
        };
        View.Home.DisplayButton.Click += (_, _) => MoveToNextMonitor();
        View.SettingsPage.QuitButton.Click += (_, _) => Close();
        View.Notice.DismissButton.Click += (_, _) => _viewModel.DismissNotice();
    }

    private bool AnimationsEnabled =>
        _viewModel.Settings.Animations && SystemParameters.ClientAreaAnimation && (RenderCapability.Tier >> 16) > 0;

    /// <summary>Called when the user launches the app a second time.</summary>
    public void Reveal()
    {
        Visibility = Visibility.Visible;
        Reposition();
        _viewModel.OpenCommand.Execute(null);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        SetCanActivate(handle, false);

        _source = HwndSource.FromHwnd(handle);
        _source.AddHook(WndProc);
        _fullScreen = new FullScreenWatcher(handle, OnFullScreenChanged);
        _backdrop = new LiveBackdrop(handle, View.SetBackdrop, _log);
        if (!NativeMethods.RegisterHotKey(handle, HotKeyId,
                NativeMethods.ModControl | NativeMethods.ModAlt | NativeMethods.ModNoRepeat, 'N'))
        {
            _log.Error("Ctrl+Alt+N is already taken; keyboard opening is unavailable");
        }

        NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;

        RefreshClock();
        _viewModel.Status.UpdateNetwork(SystemStatus.NetworkAvailable());
        RefreshPower();
        Reposition();
        ApplyVisualPreferences();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            _viewModel.CollapseCommand.Execute(null);
            e.Handled = true;
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (_keyboardMode)
        {
            _viewModel.CollapseCommand.Execute(null);
        }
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
        _ticker.Stop();
        _noticeTimer.Stop();
        _outsideClick.Dispose();
        _fullScreen?.Dispose();
        _backdrop?.Dispose();
        if (_source is not null)
        {
            NativeMethods.UnregisterHotKey(_source.Handle, HotKeyId);
            _source.RemoveHook(WndProc);
        }

        NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
        _viewModel.PropertyChanged -= OnViewModelChanged;
        _viewModel.Music.PropertyChanged -= OnModuleChanged;
        _viewModel.Prayer.PropertyChanged -= OnModuleChanged;
        _viewModel.Settings.PropertyChanged -= OnSettingChanged;
        base.OnClosed(e);
    }

    private static void SetCanActivate(IntPtr window, bool canActivate)
    {
        // Always out of Alt+Tab; activatable only while being driven by the keyboard.
        var style = NativeMethods.GetWindowLongPtr(window, NativeMethods.GwlExStyle).ToInt64();
        style |= NativeMethods.WsExToolWindow;
        style = canActivate ? style & ~NativeMethods.WsExNoActivate : style | NativeMethods.WsExNoActivate;
        NativeMethods.SetWindowLongPtr(window, NativeMethods.GwlExStyle, new IntPtr(style));
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        _fullScreen?.HandleMessage(message, wParam, lParam);

        switch (message)
        {
            case NativeMethods.WmMouseActivate when !_keyboardMode:
                handled = true;
                return new IntPtr(NativeMethods.MaNoActivate);
            case NativeMethods.WmHotKey when (int)wParam == HotKeyId:
                handled = true;
                ToggleFromKeyboard();
                break;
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

    private void ToggleFromKeyboard()
    {
        if (_viewModel.IsExpanded || _source is null)
        {
            _viewModel.CollapseCommand.Execute(null);
            return;
        }

        Visibility = Visibility.Visible;
        _previousForeground = NativeMethods.GetForegroundWindow();
        _keyboardMode = true;
        KeyboardMode.SetIsEnabled(View, true);
        SetCanActivate(_source.Handle, true);
        NativeMethods.SetForegroundWindow(_source.Handle);
        Activate();
        _viewModel.OpenCommand.Execute(null);
        _log.Info("Opened with the keyboard");
    }

    private void EndKeyboardMode()
    {
        if (!_keyboardMode || _source is null)
        {
            return;
        }

        _keyboardMode = false;
        KeyboardMode.SetIsEnabled(View, false);
        Keyboard.ClearFocus();
        SetCanActivate(_source.Handle, false);
        if (NativeMethods.GetForegroundWindow() == _source.Handle && _previousForeground != IntPtr.Zero)
        {
            NativeMethods.SetForegroundWindow(_previousForeground);
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(IslandViewModel.State))
        {
            return;
        }

        var state = _viewModel.State;
        View.Show(state, AnimationsEnabled);
        _log.Info($"State: {state}");

        if (_viewModel.IsExpanded != _wasExpanded)
        {
            _wasExpanded = _viewModel.IsExpanded;
            _log.Info(_wasExpanded ? "Island expanded" : "Island collapsed");
            if (_wasExpanded)
            {
                if (!_outsideClick.Start())
                {
                    _log.Error("Mouse hook unavailable; outside clicks will not close the panel");
                }
            }
            else
            {
                _outsideClick.Stop();
                _viewModel.Music.IsPlaying = false;
                EndKeyboardMode();
            }
        }

        _noticeTimer.Stop();
        if (state == IslandState.Notification)
        {
            _noticeTimer.Start();
        }

        if (state == IslandState.Home)
        {
            _cpu.Reset();
            RefreshPower();
            UpdateDisplayButton(Monitors.All().Count);
        }

        _backdrop?.SetExpanded(state != IslandState.Compact);
        UpdateTicker();

        if (_keyboardMode)
        {
            Dispatcher.BeginInvoke(
                () => View.CurrentPage.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)),
                DispatcherPriority.ContextIdle);
        }
    }

    private void OnModuleChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MusicViewModel.IsPlaying) or nameof(PrayerViewModel.IsPreview))
        {
            UpdateTicker();
        }
    }

    /// <summary>One timer, running only while the visible page has something that changes.</summary>
    private void UpdateTicker()
    {
        var state = _viewModel.State;
        TimeSpan? interval = state switch
        {
            IslandState.Home => TimeSpan.FromSeconds(1),
            IslandState.Music or IslandState.Lyrics when _viewModel.Music.IsPlaying => TimeSpan.FromMilliseconds(200),
            IslandState.Prayer when _viewModel.Prayer.IsPreview => TimeSpan.FromSeconds(1),
            _ => null,
        };

        _ticker.Stop();
        if (interval is { } value)
        {
            _ticker.Interval = value;
            OnTick(first: true);
            _ticker.Start();
        }
    }

    private void OnTick() => OnTick(first: false);

    private void OnTick(bool first)
    {
        switch (_viewModel.State)
        {
            case IslandState.Home:
                if (_cpu.Sample() is { } percent)
                {
                    _viewModel.Status.AddCpuSample(percent);
                }

                break;
            case IslandState.Music or IslandState.Lyrics when !first:
                _viewModel.Music.Advance(_ticker.Interval);
                break;
            case IslandState.Prayer:
                _viewModel.Prayer.Update(DateTime.Now);
                break;
        }
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_store.Save(_viewModel.Settings))
        {
            _log.Error("Settings could not be saved");
        }

        ApplyVisualPreferences();
    }

    private void ApplyVisualPreferences()
    {
        var opaque = SystemParameters.HighContrast || !SystemStatus.TransparencyEnabled();
        View.Island.IsOpaque = opaque;
        _backdrop?.SetEnabled(_viewModel.Settings.LiveBlur && !opaque);
    }

    private void OnEnvironmentChanged()
    {
        ApplyVisualPreferences();
        Reposition();
    }

    private void OnPowerOrTimeChanged()
    {
        TimeZoneInfo.ClearCachedData();
        RefreshClock();
        RefreshPower();
    }

    private void OnNetworkChanged(object? sender, NetworkAvailabilityEventArgs e) =>
        Dispatcher.BeginInvoke(() => _viewModel.ApplyNetwork(e.IsAvailable));

    private void RefreshClock()
    {
        var now = DateTime.Now;
        _viewModel.UpdateClock(now);
        _clock.Stop();
        _clock.Interval = IslandViewModel.UntilNextMinute(now);
        _clock.Start();
    }

    private void RefreshPower()
    {
        var (percent, pluggedIn) = SystemStatus.ReadPower();
        _viewModel.ApplyPower(percent, pluggedIn);
    }

    private void Reposition()
    {
        if (_source is null)
        {
            return;
        }

        var monitors = Monitors.All();
        UpdateDisplayButton(monitors.Count);
        if (monitors.Count == 0)
        {
            return;
        }

        var monitor = monitors.FirstOrDefault(m => m.Device == _monitorDevice) ?? monitors[0];
        var bounds = Placement.TopCenter(
            monitor.WorkArea, IslandGeometry.HostWidth, IslandGeometry.HostHeight, monitor.Dpi);
        NativeMethods.SetWindowPos(_source.Handle, NativeMethods.HwndTopMost,
            bounds.Left, bounds.Top, bounds.Width, bounds.Height, NativeMethods.SwpNoActivate);
    }

    private void UpdateDisplayButton(int monitorCount)
    {
        var button = View.Home.DisplayButton;
        button.IsEnabled = monitorCount > 1;
        button.ToolTip = monitorCount > 1 ? "Pindah layar" : "Hanya satu layar terdeteksi";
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

    private void OnGlobalMouseDown(int x, int y)
    {
        if (!IsVisible)
        {
            return;
        }

        var bounds = View.IslandBounds;
        var topLeft = View.PointToScreen(bounds.TopLeft);
        var bottomRight = View.PointToScreen(bounds.BottomRight);
        if (x < topLeft.X || x >= bottomRight.X || y < topLeft.Y || y >= bottomRight.Y)
        {
            // Leave the hook callback quickly; collapse on the next dispatcher turn.
            Dispatcher.BeginInvoke(() => _viewModel.CollapseCommand.Execute(null));
        }
    }

    private void OnFullScreenChanged(bool active)
    {
        // Only react when the full-screen window shares the island's monitor.
        if (active && (!_viewModel.Settings.HideInFullScreen || _source is null
            || NativeMethods.MonitorFromWindow(NativeMethods.GetForegroundWindow(), NativeMethods.MonitorDefaultToNearest)
               != NativeMethods.MonitorFromWindow(_source.Handle, NativeMethods.MonitorDefaultToNearest)))
        {
            return;
        }

        if (active)
        {
            _viewModel.CollapseCommand.Execute(null);
        }

        Visibility = active ? Visibility.Hidden : Visibility.Visible;
        _backdrop?.SetPaused(active);
        _log.Info(active ? "Hidden for a full-screen app" : "Shown again");
    }
}
