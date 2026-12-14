using System.IO;
using System.Windows;
using System.Windows.Threading;
using NovaIsland.App.Rendering;
using NovaIsland.App.Services;
using NovaIsland.Core.Island;
using NovaIsland.Core.Logging;
using NovaIsland.Core.Settings;

namespace NovaIsland.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private FileLogger? _log;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Developer option: draw every state to a PNG and exit, without touching the desktop.
        if (e.Args is ["--render-previews", var target])
        {
            PreviewRenderer.Render(target);
            Shutdown();
            return;
        }

        _instance = SingleInstance.TryAcquire();
        if (_instance is null)
        {
            SingleInstance.SignalExisting();
            Shutdown();
            return;
        }

        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NovaIsland");
        _log = new FileLogger(Path.Combine(folder, "logs", "nova.log"));
        _log.Info($"Starting NOVA Island {typeof(App).Assembly.GetName().Version}");

        DispatcherUnhandledException += OnDispatcherException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _log.Error("Unhandled exception", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => _log.Error("Unobserved task exception", args.Exception);

        var store = new SettingsStore(Path.Combine(folder, "settings.json"));
        var window = new IslandWindow(new IslandViewModel(store.Load()), store, _log);
        MainWindow = window;
        window.Show();

        _instance.ListenForActivation(() => Dispatcher.BeginInvoke(window.Reveal));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        _log?.Info("Exited");
        base.OnExit(e);
    }

    private void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // The UI state is unknown after this, so record it and close cleanly.
        _log?.Error("UI thread exception", e.Exception);
        e.Handled = true;
        Shutdown(1);
    }
}
