using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Net.Http;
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
using NovaIsland.Core.Performance;
using NovaIsland.Core.Visibility;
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
    // One-shot: armed only while a hover-open or auto-collapse is pending, so an idle island has no timer running.
    private readonly DispatcherTimer _hoverTimer = new();
    private readonly HoverBehavior _hover;
    private readonly HttpClient _http = new();
    private readonly OutsideClickWatcher _outsideClick;
    private readonly CpuMeter _cpu = new();
    private readonly WindowsPerformanceSource _performance = new();
    private readonly DispatcherTimer _performanceTimer = new();
    private bool _performanceBusy;
    private FullScreenWatcher? _fullScreen;
    private LiveBackdrop? _backdrop;
    private HwndSource? _source;
    private readonly Dictionary<string, WallpaperImage> _scenes = new(StringComparer.OrdinalIgnoreCase);
    private WallpaperImage? _wallpaper;
    private WallpaperImage? _custom;
    private WallpaperImage? _solid;
    private (string Path, WallpaperImage Image)? _pending;
    private string? _previewKey;
    private string? _loadingImage;
    private string? _failedImage;
    private bool _dialogOpen;
    private readonly LocalLrcProvider _localLyrics;
    private readonly LyricsCoordinator _lyricsCoordinator;
    private readonly MediaSession _media;
    private string _lastMediaLog = "";
    private readonly AudioMeter _audio = new();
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
        View.SetPosition(viewModel.Settings.Position, viewModel.Settings.VerticalOffset);
        View.Attach(viewModel, () => Motion);

        // Music: the Windows media session, and lyrics from .lrc files the user chose.
        var settings = viewModel.Settings;
        _localLyrics = new LocalLrcProvider(() => settings.LyricsFolder, key => settings.LrcFiles.GetValueOrDefault(key));
        // Local files first (the user's own choice wins), then LRCLIB when switched on.
        // NOVA_LYRICS_ENDPOINT only exists so the smoke test can point the provider at a local stand-in server.
        var lrclib = new LrclibProvider(_http, () => settings.OnlineLyrics, Environment.GetEnvironmentVariable("NOVA_LYRICS_ENDPOINT"));
        _lyricsCoordinator = new LyricsCoordinator(
            viewModel.Music, new LyricsService([_localLyrics, lrclib]), e => _log.Error("Lyrics lookup failed", e));

        _hover = new HoverBehavior(viewModel, () => _keyboardMode || _dialogOpen || Mouse.LeftButton == MouseButtonState.Pressed);
        _hoverTimer.Tick += (_, _) =>
        {
            _hoverTimer.Stop();
            _hover.Tick(DateTime.UtcNow);
            ScheduleHover();
        };
        _media = new MediaSession(log, OnMediaChanged);
        viewModel.Music.AttachController(_media);
        viewModel.Music.LoadLrcRequested += ChooseLrcFile;
        viewModel.Music.RescanRequested += () =>
        {
            _log.Info("Lyrics lookup requested again by the user");
            _localLyrics.Rescan();
            _lyricsCoordinator.Refresh();
        };

        _outsideClick = new OutsideClickWatcher(OnGlobalMouseDown);
        _clock.Tick += (_, _) => RefreshClock();
        _ticker.Tick += (_, _) => OnTick();
        _noticeTimer.Tick += (_, _) => _viewModel.DismissNotice();
        _saveTimer.Tick += (_, _) => SaveSettings();

        _viewModel.PropertyChanged += OnViewModelChanged;
        _viewModel.Music.PropertyChanged += OnModuleChanged;
        _viewModel.Prayer.PropertyChanged += OnModuleChanged;
        _viewModel.Settings.PropertyChanged += OnSettingChanged;

        // NOVA_DISABLE_HOVER exists only so the scripted smoke test is not raced by hover-opening.
        var hoverEnabled = Environment.GetEnvironmentVariable("NOVA_DISABLE_HOVER") != "1";
        View.Island.MouseEnter += (_, _) =>
        {
            _noticeTimer.Stop();
            if (hoverEnabled)
            {
                _hover.PointerEntered(DateTime.UtcNow);
                ScheduleHover();
            }
        };
        View.Island.MouseLeave += (_, _) =>
        {
            if (hoverEnabled)
            {
                _hover.PointerLeft(DateTime.UtcNow);
                ScheduleHover();
            }

            if (_viewModel.State == IslandState.Notification)
            {
                _noticeTimer.Start();
            }
        };
        _performanceTimer.Tick += OnPerformanceTick;
        _viewModel.Performance.ActiveChanged += OnPerformanceActive;
        View.SystemPage.DisplayButton.Click += (_, _) => MoveToNextMonitor();
        View.SettingsPage.DisplayButton.Click += (_, _) => MoveToNextMonitor();
        View.SettingsPage.ResetButton.Click += (_, _) =>
        {
            _viewModel.Settings.Reset();
            _log.Info("Settings reset to defaults");
        };
        View.SettingsPage.ChooseImageButton.Click += (_, _) => ChooseImage();
        View.SettingsPage.ApplyImageButton.Click += (_, _) => ApplyImage();
        View.SettingsPage.ChooseLyricsFolderButton.Click += (_, _) => ChooseLyricsFolder();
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
        _ = _media.StartAsync();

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
        if (_keyboardMode && !_dialogOpen)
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

    /// <summary>Sampling exists only while the Performance page is open: Open on entry, Close (counters released) on exit.</summary>
    private void OnPerformanceActive(bool active)
    {
        _performanceTimer.Stop();
        if (!active)
        {
            _performance.Close();
            return;
        }

        _performance.Open();
        // First reading shortly after opening (rates need two readings), then at the configured interval.
        _performanceTimer.Interval = TimeSpan.FromMilliseconds(700);
        _performanceTimer.Start();
    }

    private async void OnPerformanceTick(object? sender, EventArgs e)
    {
        _performanceTimer.Interval = TimeSpan.FromSeconds(_viewModel.Settings.PerformanceInterval);
        if (_performanceBusy || Visibility != Visibility.Visible || !_viewModel.Performance.Active)
        {
            return;
        }

        _performanceBusy = true;
        try
        {
            var snapshot = await Task.Run(_performance.Sample);
            _viewModel.Performance.Apply(snapshot);
        }
        catch (Exception ex)
        {
            _log.Error("Performance sample failed", ex);
        }
        finally
        {
            _performanceBusy = false;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _performanceTimer.Stop();
        _viewModel.Performance.ActiveChanged -= OnPerformanceActive;
        _performance.Close();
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
        _media.Dispose();
        _audio.Dispose();
        _hoverTimer.Stop();
        _hover.Dispose();
        _lyricsCoordinator.Dispose();
        _http.Dispose();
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
        if (HotZoneProbe)
        {
            ProbeMessage(message);
        }

        switch (message)
        {
            // No non-client area at all: the whole window is the island's canvas, so the top of the
            // island really is the top of the screen. Some systems reserve a caption-sized strip here
            // even for borderless windows, which would push the pill down.
            case 0x0083 when wParam != IntPtr.Zero: // WM_NCCALCSIZE
                handled = true;
                return IntPtr.Zero;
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
        ScheduleHover();
        View.Show(state, animate: true);
        _log.Info($"State: {state}");

        if (_viewModel.IsExpanded != _wasExpanded)
        {
            _wasExpanded = _viewModel.IsExpanded;
            _log.Info(_wasExpanded ? "Island expanded" : "Island collapsed");
            var trace = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            trace.Tick += (_, _) => { trace.Stop(); if (_source is null) { return; } NativeMethods.GetWindowRect(_source.Handle, out var rect);
                var onScreen = View.Compact.PointToScreen(new Point(0, 0));
                _log.Info($"Layout settled {View.Describe()}, window {rect.Left},{rect.Top} {rect.Right - rect.Left}x{rect.Bottom - rect.Top}, compact on screen {onScreen.X:0},{onScreen.Y:0}, screen {SystemParameters.PrimaryScreenWidth}x{SystemParameters.PrimaryScreenHeight}, view on screen {View.PointToScreen(new Point(0, 0)).Y:0}, view {View.ActualHeight:0}, win {ActualHeight:0} top {Top:0.#} content {((FrameworkElement)Content).ActualHeight:0}, hdpi {VisualTreeHelper.GetDpi(this).DpiScaleY}"); };
            trace.Start();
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
                // The visualizer needs ten readings a second; everything else is fine at five.
                interval = TimeSpan.FromMilliseconds(VisualizerActive ? 100 : 200);
            }
            else if (state == IslandState.System
                || (_viewModel.Prayer.IsPreview && state is IslandState.Prayer or IslandState.Home or IslandState.Compact))
            {
                interval = TimeSpan.FromSeconds(1);
            }
        }

        _ticker.Stop();
        if (interval is null)
        {
            View.Compact.ResetLevels();
        }

        if (interval is { } value)
        {
            _ticker.Interval = value;
            SampleStatus();
            _ticker.Start();
        }
    }

    /// <summary>The bars move only while they can be seen: closed pill, music playing, option on, motion allowed.</summary>
    private bool VisualizerActive => _viewModel.State == IslandState.Compact && _viewModel.Music.IsPlaying
        && _viewModel.IsMusicPill && _viewModel.Closed.Visualizer && !ReducedMotion;

    private void OnTick()
    {
        _viewModel.Music.Advance(_ticker.Interval);
        if (VisualizerActive)
        {
            View.Compact.SetLevel(Math.Max(0, _audio.Peak()));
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

    private void ScheduleHover()
    {
        if (_hover.NextDue is not { } due)
        {
            _hoverTimer.Stop();
            return;
        }

        _hoverTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, (due - DateTime.UtcNow).TotalMilliseconds));
        _hoverTimer.Start();
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.OnlineLyrics))
        {
            // Switching the online source on or off applies to the song that is playing now.
            _viewModel.Music.MarkSearching();
            _lyricsCoordinator.Refresh();
        }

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
        View.SetPosition(_viewModel.Settings.Position, _viewModel.Settings.VerticalOffset);
        View.Show(_viewModel.State, animate: false);
        ApplyAppearance();
        Reposition();
        UpdateTicker();
        UpdateLayout();
        _log.Info($"Layout {View.Describe()}");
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

    private static string ImageKey(string path)
    {
        var file = new FileInfo(path);
        return string.Create(CultureInfo.InvariantCulture, $"{path}|{file.LastWriteTimeUtc.Ticks}|{file.Length}");
    }

    /// <summary>The picture behind the glass for the chosen source. Null while a file is still loading.</summary>
    private WallpaperImage? CurrentBackground()
    {
        var settings = _viewModel.Settings;
        switch (settings.Source)
        {
            case BackgroundSource.Preset:
                if (!_scenes.TryGetValue(settings.Preset, out var scene))
                {
                    _scenes[settings.Preset] = scene = Scenes.Image(settings.Preset);
                }

                return scene;
            case BackgroundSource.Color:
                var colour = Rgb.Parse(settings.BackgroundColor, new Rgb(0x4A, 0x5A, 0x8C));
                return _solid is { } solid && solid.Key == "color|" + colour.Hex
                    ? solid
                    : _solid = Wallpaper.Solid("color|" + colour.Hex, colour);
            case BackgroundSource.Image:
                if (!string.IsNullOrEmpty(settings.ImagePath) && File.Exists(settings.ImagePath))
                {
                    var key = ImageKey(settings.ImagePath);
                    if (_custom?.Key == key)
                    {
                        return _custom;
                    }

                    if (_failedImage != key)
                    {
                        LoadCustomImage(settings.ImagePath, key);
                    }
                }

                return _custom is not null && _custom.Key == (settings.ImagePath is { } p && File.Exists(p) ? ImageKey(p) : "")
                    ? _custom
                    : _wallpaper; // while loading, or when the file cannot be read
            default:
                return _wallpaper;
        }
    }

    private async void LoadCustomImage(string path, string key)
    {
        if (_loadingImage == key)
        {
            return;
        }

        _loadingImage = key;
        try
        {
            var image = await Task.Run(() => Wallpaper.LoadFile(path, key));
            if (image is null)
            {
                _failedImage = key;
                _log.Info("Background image could not be read; using the Windows wallpaper");
            }
            else
            {
                _custom = image;
                _log.Info($"Background image loaded {image.Width}x{image.Height}, main colour {image.Dominant?.Hex ?? "none"}");
            }

            ApplyAppearance();
        }
        catch (Exception e)
        {
            _failedImage = key;
            _log.Error("Background image failed", e);
        }
        finally
        {
            _loadingImage = null;
        }
    }

    /// <summary>Theme colours, material, and the picture behind the glass.</summary>
    private void ApplyAppearance()
    {
        var settings = _viewModel.Settings;
        var live = settings.Source == BackgroundSource.Live && !Opaque;
        var image = live ? null : CurrentBackground();
        var theme = settings.ResolveTheme(live ? new BackdropInfo(null, 0.45) : image?.Info ?? BackdropInfo.Unknown);
        View.ApplyTheme(theme);
        var description = $"{theme.Accent.Hex} ({settings.Source}"
            + (settings.Source == BackgroundSource.Preset ? $" {settings.Preset}" : "")
            + (image is not null ? $", scrim {theme.Scrim:0.00}" : "") + ")";
        if (description != _loggedTheme)
        {
            _loggedTheme = description;
            _log.Info($"Theme accent {description}");
        }

        View.Island.IsOpaque = Opaque;
        if (_backdrop is not null)
        {
            _backdrop.Strength = settings.Blur;
            _backdrop.SetEnabled(live);
        }

        UpdatePreview(image);
        UpdateBackdrop(image);
    }

    private void UpdatePreview(WallpaperImage? image)
    {
        if (image?.Key == _previewKey)
        {
            return;
        }

        _previewKey = image?.Key;
        View.SetPreview(image is null ? null : Wallpaper.ToBitmap(image));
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

    /// <summary>The blurred piece of the picture behind the island, made once per change. No screen capture.</summary>
    private void UpdateBackdrop(WallpaperImage? image)
    {
        var settings = _viewModel.Settings;
        if (settings.Source == BackgroundSource.Live && !Opaque)
        {
            return; // the live backdrop supplies the picture
        }

        if (Opaque || image is null || _source is null || !NativeMethods.GetWindowRect(_source.Handle, out var rect))
        {
            View.SetBackdrop(null);
            return;
        }

        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        var (outputWidth, outputHeight) = BackdropBlur.OutputSize(width, height);
        int[] pixels;
        if (settings.Source == BackgroundSource.Wallpaper)
        {
            // The wallpaper is aligned with the screen, so the island shows what is really behind it.
            var monitor = CurrentMonitor(Monitors.All());
            if (monitor is null)
            {
                return;
            }

            pixels = BackdropBlur.FromWallpaper(
                image.Pixels, image.Width, image.Height, monitor.Bounds.Width, monitor.Bounds.Height,
                rect.Left - monitor.Bounds.Left, rect.Top - monitor.Bounds.Top, width, height,
                outputWidth, outputHeight, settings.Blur);
        }
        else
        {
            // Pictures, scenes and colours fill the window, so every shape shows the same picture.
            pixels = BackdropBlur.FromWallpaper(
                image.Pixels, image.Width, image.Height, width, height, 0, 0, width, height,
                outputWidth, outputHeight, settings.Blur);
        }

        var bitmap = BitmapSource.Create(
            outputWidth, outputHeight, 96, 96, PixelFormats.Bgra32, null, pixels, outputWidth * 4);
        bitmap.Freeze();
        View.SetBackdrop(bitmap);
    }

    // ---- music: the Windows media session and lyrics files ----

    /// <summary>Called on a background thread by the media session.</summary>
    private void OnMediaChanged(MediaSnapshot? snapshot, System.Windows.Media.Imaging.BitmapSource? artwork) =>
        Dispatcher.InvokeAsync(() =>
        {
            var music = _viewModel.Music;
            music.ApplyMedia(snapshot);
            music.SetArtwork(music.IsLive ? artwork : null);

            var summary = snapshot is { IsShownAsMusic: true }
                ? $"{snapshot.Status} / {snapshot.Kind} / {snapshot.App} / {snapshot.Title} - {snapshot.Artist}"
                : snapshot is null ? "none" : $"ignored {snapshot.Status} / {snapshot.Kind} / {snapshot.App}";
            if (summary != _lastMediaLog)
            {
                _lastMediaLog = summary;
                _log.Info($"Media: {summary}");
            }
        });

    private void ChooseLrcFile()
    {
        if (_viewModel.Music.CurrentTrack is not { } track)
        {
            return;
        }

        _dialogOpen = true;
        string? chosen = null;
        try
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Pilih file lirik untuk lagu ini",
                Filter = "Lirik LRC|*.lrc|Semua berkas|*.*",
                CheckFileExists = true,
            };
            if (dialog.ShowDialog(this) == true)
            {
                chosen = dialog.FileName;
            }
        }
        finally
        {
            _dialogOpen = false;
        }

        if (chosen is null)
        {
            return;
        }

        var files = new Dictionary<string, string>(_viewModel.Settings.LrcFiles) { [track.Key] = chosen };
        _viewModel.Settings.LrcFiles = files; // saved with the other settings
        _viewModel.Music.MarkSearching();
        _lyricsCoordinator.Refresh();
        _log.Info("A lyrics file was chosen for the current song");
    }

    private void ChooseLyricsFolder()
    {
        _dialogOpen = true;
        string? chosen = null;
        try
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Pilih folder berisi file .lrc" };
            if (dialog.ShowDialog(this) == true)
            {
                chosen = dialog.FolderName;
            }
        }
        finally
        {
            _dialogOpen = false;
        }

        if (!string.IsNullOrEmpty(chosen))
        {
            _viewModel.Settings.LyricsFolder = chosen;
            _localLyrics.Rescan();
            _lyricsCoordinator.Refresh();
            _log.Info("A lyrics folder was chosen");
        }
    }

    // ---- choosing a picture: preview first, then apply ----

    private async void ChooseImage()
    {
        _dialogOpen = true;
        string? chosen = null;
        try
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Pilih gambar latar",
                Filter = "Gambar|*.jpg;*.jpeg;*.png;*.webp;*.bmp|Semua berkas|*.*",
                CheckFileExists = true,
            };
            if (dialog.ShowDialog(this) == true)
            {
                chosen = dialog.FileName;
            }
        }
        finally
        {
            _dialogOpen = false;
        }

        if (chosen is null)
        {
            return;
        }

        var settingsPage = View.SettingsPage;
        settingsPage.ApplyImageButton.IsEnabled = false;
        settingsPage.ImageInfo.Text = Path.GetFileName(chosen);
        settingsPage.ImageNote.Text = "Memuat…";
        WallpaperImage? image = null;
        try
        {
            image = await Task.Run(() => Wallpaper.LoadFile(chosen, ImageKey(chosen)));
        }
        catch (Exception e)
        {
            _log.Error("Preview image failed", e);
        }

        if (image is null)
        {
            _pending = null;
            settingsPage.ImageNote.Text = "Gambar tidak dapat dibaca. Coba JPG, PNG, atau WEBP lain.";
            _log.Info("Chosen image could not be read");
            return;
        }

        _pending = (chosen, image);
        View.SetImagePreview(Wallpaper.ToBitmap(image));
        settingsPage.ImageNote.Text = "Pratinjau. Tekan Terapkan untuk memakainya.";
        settingsPage.ApplyImageButton.IsEnabled = true;
        _log.Info("Image chosen for preview");
    }

    private void ApplyImage()
    {
        if (_pending is not { } pending)
        {
            return;
        }

        _custom = pending.Image;
        _failedImage = null;
        _viewModel.Settings.ImagePath = pending.Path;
        _viewModel.Settings.Source = BackgroundSource.Image;
        View.SettingsPage.ApplyImageButton.IsEnabled = false;
        View.SettingsPage.ImageNote.Text = "Diterapkan.";
        _pending = null;
        _log.Info("Background image applied");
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
        // After sleep the monitors and their scaling can differ, so place the window again.
        Reposition();
        RefreshWallpaper();
        _media.Refresh();
    }

    private void OnNetworkChanged(object? sender, NetworkAvailabilityEventArgs e) =>
        Dispatcher.BeginInvoke(() =>
        {
            _viewModel.ApplyNetwork(e.IsAvailable);
            if (e.IsAvailable && _viewModel.Music.LyricsFailed)
            {
                _lyricsCoordinator.Refresh(); // the lookup failed for lack of a connection; try again now
            }
        });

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
            monitor.Dpi, _viewModel.Settings.Position, _viewModel.Settings.HorizontalOffset);
        NativeMethods.SetWindowPos(_source.Handle, NativeMethods.HwndTopMost,
            bounds.Left, bounds.Top, bounds.Width, bounds.Height, NativeMethods.SwpNoActivate);
        _log.Info($"Placed {_viewModel.Settings.Position} at {bounds.Left},{bounds.Top} {bounds.Width}x{bounds.Height} dpi {monitor.Dpi}, inset {Placement.TopInset(_viewModel.Settings.Position, _viewModel.Settings.VerticalOffset)}, island top {View.IslandTop:0.#}");
        UpdateBackdrop(CurrentBackground());
        if (HotZoneProbe)
        {
            ApplyHotZoneProbe(bounds.Left, bounds.Top, bounds.Width, monitor.WorkArea.Width, (int)monitor.Dpi);
        }
    }

    /// <summary>
    /// Experiment only (NOVA_HOTZONE_PROBE=1): clip the layered window to the hot zone strip and give it a nearly
    /// invisible (alpha 1) background so the strip can be hit-tested, then log which mouse messages reach it.
    /// Used by tests/smoke/HotZoneProbe.ps1 to answer whether a window region can receive hover without taking clicks.
    /// </summary>
    private static readonly bool HotZoneProbe = Environment.GetEnvironmentVariable("NOVA_HOTZONE_PROBE") == "1";
    private readonly Dictionary<int, int> _probeCounts = [];

    private void ApplyHotZoneProbe(int hostLeft, int hostTop, int hostWidth, int workWidth, int dpi)
    {
        if (_source is null)
        {
            return;
        }

        var zone = HotZoneGeometry.Compute(hostWidth, workWidth, dpi);
        Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(1, 255, 255, 255));
        var region = NativeMethods.CreateRectRgn(zone.X, zone.Y, zone.X + zone.Width, zone.Y + zone.Height);
        var result = NativeMethods.SetWindowRgn(_source.Handle, region, true);
        _log.Info($"HOTZONE probe rect x={hostLeft + zone.X} y={hostTop + zone.Y} w={zone.Width} h={zone.Height} dpi={dpi} region={(result != 0 ? "set" : "FAILED")}");
    }

    private void ProbeMessage(int message)
    {
        if (message is not (0x0084 or 0x0200 or 0x0201 or 0x0202 or 0x02A3))
        {
            return;
        }

        _probeCounts[message] = _probeCounts.GetValueOrDefault(message) + 1;
        var count = _probeCounts[message];
        if (count <= 3 || count % 50 == 0)
        {
            var name = message switch { 0x0084 => "WM_NCHITTEST", 0x0200 => "WM_MOUSEMOVE", 0x0201 => "WM_LBUTTONDOWN", 0x0202 => "WM_LBUTTONUP", _ => "WM_MOUSELEAVE" };
            _log.Info($"HOTZONE msg {name} #{count}");
        }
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
        if (!IsVisible || _dialogOpen)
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
