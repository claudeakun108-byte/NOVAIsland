using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NovaIsland.App.Animations;
using NovaIsland.App.Controls;
using NovaIsland.App.Native;
using NovaIsland.App.Services;
using NovaIsland.App.Theming;
using NovaIsland.Core.Island;
using NovaIsland.Core.Logging;
using NovaIsland.Core.Music;
using NovaIsland.Core.Prayer;
using NovaIsland.Core.Rendering;
using NovaIsland.Core.Settings;
using NovaIsland.Core.Theming;

namespace NovaIsland.App;

/// <summary>
/// Win32 behaviour around the island: placement, focus, hotkey, timers, wallpaper and system events. The window
/// has a fixed size and fully transparent pixels let clicks through to whatever is underneath.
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
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly OutsideClickWatcher _outsideClick;
    private readonly CpuMeter _cpu = new();
    private FullScreenWatcher? _fullScreen;
    private LiveBackdrop? _backdrop;
    private HwndSource? _source;
    private WallpaperImage? _wallpaper;
    private string? _loggedTheme;
    private DateTime _cpuSampled;
    private IntPtr _previousForeground;
    private bool _readingWallpaper;
    private bool _applyPending;
    private bool _keyboardMode;
    private bool _wasExpanded;

    public IslandWindow(IslandViewModel viewModel, SettingsStore store, FileLogger log)
    {
        _viewModel = viewModel;
        _store = store;
        _log = log;
        InitializeComponent();
        Width = IslandGeometry.HostWidth;
        Height = IslandGeometry.HostHeight;
        View.SetPosition(viewModel.Settings.Position);
        View.Attach(viewModel, () => Motion);

        _outsideClick = new OutsideClickWatcher(OnGlobalMouseDown);
        _clock.Tick += (_, _) => RefreshClock();
        _ticker.Tick += (_, _) => OnTick();
        _noticeTimer.Tick += (_, _) => _viewModel.DismissNotice();
        _saveTimer.Tick += (_, _) => SaveSettings();

        _viewModel.PropertyChanged += OnViewModelChanged;
        _viewModel.Music.PropertyChanged += OnModuleChanged;
        _viewModel.Prayer.PropertyChanged += OnModuleChanged;
        _viewModel.Settings.PropertyChanged += OnSettingChanged;

        View.Island.MouseEnter += (_, _) => _noticeTimer.Stop();
        View.Island.MouseLeave += (_, _) =>
        {
            if (_viewModel.State == IslandState.Notification)
            {
                _noticeTimer.Start();
            }
        };
        View.SystemPage.DisplayButton.Click += (_, _) => MoveToNextMonitor();
        View.SettingsPage.DisplayButton.Click += (_, _) => MoveToNextMonitor();
        View.SettingsPage.ResetButton.Click += (_, _) =>
        {
            _viewModel.Settings.Reset();
            _log.Info("Settings reset to defaults");
        };
        View.SettingsPage.QuitButton.Click += (_, _) => Close();
        View.Notice.DismissButton.Click += (_, _) => _viewModel.DismissNotice();
    }

    private bool ReducedMotion => _viewModel.Settings.ReducedMotion || !SystemParameters.ClientAreaAnimation
        || (RenderCapability.Tier >> 16) == 0;

    private MotionProfile Motion =>
        new(ReducedMotion, _viewModel.Settings.AnimationSpeed, _viewModel.Settings.Motion);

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
        ApplyAppearance();
        Reposition();
        RefreshWallpaper();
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
        // Windows applies its own suggested bounds first; place the window again afterwards.
        Dispatcher.BeginInvoke(Reposition, DispatcherPriority.Background);
    }

    protected override void OnClosed(EventArgs e)
    {
        _clock.Stop();
        _ticker.Stop();
        _noticeTimer.Stop();
        if (_saveTimer.IsEnabled)
        {
            SaveSettings();
        }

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
                // Includes a new wallpaper and the transparency or animation switches.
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
        if (e.PropertyName == nameof(IslandViewModel.Activity))
        {
            if (_viewModel.State == IslandState.Compact)
            {
                View.Show(IslandState.Compact, animate: true);
            }

            UpdateTicker();
            return;
        }

        if (e.PropertyName != nameof(IslandViewModel.State))
        {
            return;
        }

        var state = _viewModel.State;
        View.Show(state, animate: true);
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

                RefreshPower();
                RefreshWallpaper();
            }
            else
            {
                _outsideClick.Stop();
                EndKeyboardMode();
            }
        }

        _noticeTimer.Stop();
        if (state == IslandState.Notification)
        {
            _noticeTimer.Start();
        }

        if (state == IslandState.System)
        {
            _cpu.Reset();
            _cpuSampled = default;
        }

        if (state is IslandState.System or IslandState.Settings)
        {
            UpdateDisplayButtons(Monitors.All().Count);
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

    /// <summary>One timer, running only while something visible actually changes.</summary>
    private void UpdateTicker()
    {
        var state = _viewModel.State;
        TimeSpan? interval = null;
        if (Visibility == Visibility.Visible)
        {
            if (_viewModel.Music.IsPlaying)
            {
                interval = TimeSpan.FromMilliseconds(200);
            }
            else if (state == IslandState.System
                || (_viewModel.Prayer.IsPreview && state is IslandState.Prayer or IslandState.Home or IslandState.Compact))
            {
                interval = TimeSpan.FromSeconds(1);
            }
        }

        _ticker.Stop();
        if (interval is { } value)
        {
            _ticker.Interval = value;
            SampleStatus();
            _ticker.Start();
        }
    }

    private void OnTick()
    {
        _viewModel.Music.Advance(_ticker.Interval);
        if (_viewModel.State == IslandState.Compact && _viewModel.Music.IsPlaying && !ReducedMotion)
        {
            View.Compact.StepEqualizer();
        }

        SampleStatus();
    }

    private void SampleStatus()
    {
        var now = DateTime.Now;
        if (_viewModel.State == IslandState.System && now - _cpuSampled >= TimeSpan.FromMilliseconds(900))
        {
            _cpuSampled = now;
            if (_cpu.Sample() is { } percent)
            {
                _viewModel.Status.AddCpuSample(percent);
            }
        }

        if (_viewModel.Prayer.IsPreview)
        {
            _viewModel.Prayer.Update(now);
        }
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        _saveTimer.Stop();
        _saveTimer.Start();

        // Several settings can change at once (reset); apply them together before the next frame.
        if (!_applyPending)
        {
            _applyPending = true;
            Dispatcher.BeginInvoke(ApplySettings, DispatcherPriority.DataBind);
        }
    }

    private void ApplySettings()
    {
        _applyPending = false;
        View.SetPosition(_viewModel.Settings.Position);
        View.Show(_viewModel.State, animate: false);
        ApplyAppearance();
        Reposition();
    }

    private void SaveSettings()
    {
        _saveTimer.Stop();
        if (!_store.Save(_viewModel.Settings))
        {
            _log.Error("Settings could not be saved");
        }
    }

    private bool Opaque => SystemParameters.HighContrast || !SystemStatus.TransparencyEnabled();

    /// <summary>Theme colours, material and the kind of backdrop.</summary>
    private void ApplyAppearance()
    {
        var settings = _viewModel.Settings;
        var theme = settings.ResolveTheme(_wallpaper?.Dominant);
        View.ApplyTheme(theme);
        var description = $"{theme.Accent.Hex} ({settings.ThemeMode}"
            + (settings.ThemeMode == NovaIsland.Core.Theming.ThemeMode.Preset ? $" {settings.Preset})" : ")");
        if (description != _loggedTheme)
        {
            _loggedTheme = description;
            _log.Info($"Theme accent {description}");
        }

        View.Island.IsOpaque = Opaque;
        if (_backdrop is not null)
        {
            _backdrop.Strength = settings.Blur;
            _backdrop.SetEnabled(settings.Backdrop == BackdropMode.Live && !Opaque);
        }

        UpdateWallpaperBackdrop();
    }

    /// <summary>Reads the wallpaper away from the UI thread, and only does work when it has changed.</summary>
    private async void RefreshWallpaper()
    {
        if (_readingWallpaper)
        {
            return;
        }

        _readingWallpaper = true;
        try
        {
            var known = _wallpaper?.Key;
            var image = await Task.Run(() => Wallpaper.LoadIfChanged(known));
            if (image is not null)
            {
                _wallpaper = image;
                _log.Info(image.Dominant is { } colour
                    ? $"Wallpaper analysed, main colour {colour.Hex}"
                    : "Wallpaper analysed, no dominant colour");
                ApplyAppearance();
            }
        }
        catch (Exception e)
        {
            _log.Error("Wallpaper could not be analysed", e);
        }
        finally
        {
            _readingWallpaper = false;
        }
    }

    /// <summary>The piece of wallpaper behind the window, blurred once per change. No screen capture.</summary>
    private void UpdateWallpaperBackdrop()
    {
        var settings = _viewModel.Settings;
        if (settings.Backdrop == BackdropMode.Live && !Opaque)
        {
            return; // the live backdrop supplies the picture
        }

        if (settings.Backdrop != BackdropMode.Wallpaper || Opaque || _wallpaper is null || _source is null
            || !NativeMethods.GetWindowRect(_source.Handle, out var rect))
        {
            View.SetBackdrop(null);
            return;
        }

        var monitor = CurrentMonitor(Monitors.All());
        if (monitor is null)
        {
            return;
        }

        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        var (outputWidth, outputHeight) = BackdropBlur.OutputSize(width, height);
        var pixels = BackdropBlur.FromWallpaper(
            _wallpaper.Pixels, _wallpaper.Width, _wallpaper.Height,
            monitor.Bounds.Width, monitor.Bounds.Height,
            rect.Left - monitor.Bounds.Left, rect.Top - monitor.Bounds.Top, width, height,
            outputWidth, outputHeight, settings.Blur);
        var bitmap = BitmapSource.Create(
            outputWidth, outputHeight, 96, 96, PixelFormats.Bgra32, null, pixels, outputWidth * 4);
        bitmap.Freeze();
        View.SetBackdrop(bitmap);
    }

    private void OnEnvironmentChanged()
    {
        ApplyAppearance();
        Reposition();
        RefreshWallpaper();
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

    private MonitorDetails? CurrentMonitor(IReadOnlyList<MonitorDetails> monitors) =>
        monitors.FirstOrDefault(m => m.Device == _viewModel.Settings.Monitor) ?? monitors.FirstOrDefault();

    private void Reposition()
    {
        if (_source is null)
        {
            return;
        }

        var monitors = Monitors.All();
        UpdateDisplayButtons(monitors.Count);
        if (CurrentMonitor(monitors) is not { } monitor)
        {
            return;
        }

        var bounds = Placement.Top(monitor.WorkArea, IslandGeometry.HostWidth, IslandGeometry.HostHeight,
            monitor.Dpi, _viewModel.Settings.Position);
        NativeMethods.SetWindowPos(_source.Handle, NativeMethods.HwndTopMost,
            bounds.Left, bounds.Top, bounds.Width, bounds.Height, NativeMethods.SwpNoActivate);
        UpdateWallpaperBackdrop();
    }

    private void UpdateDisplayButtons(int monitorCount)
    {
        foreach (var button in new[] { View.SystemPage.DisplayButton, View.SettingsPage.DisplayButton })
        {
            button.IsEnabled = monitorCount > 1;
            button.ToolTip = monitorCount > 1 ? "Pindah layar" : "Hanya satu layar terdeteksi";
        }
    }

    private void MoveToNextMonitor()
    {
        var monitors = Monitors.All();
        if (monitors.Count < 2)
        {
            return;
        }

        var current = monitors.ToList().FindIndex(m => m.Device == CurrentMonitor(monitors)?.Device);
        _viewModel.Settings.Monitor = monitors[Placement.NextIndex(Math.Max(current, 0), monitors.Count)].Device;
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
        UpdateTicker();
        _log.Info(active ? "Hidden for a full-screen app" : "Shown again");
    }
}
