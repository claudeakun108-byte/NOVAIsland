using System.IO;
using System.Windows;
using System.Windows.Threading;
using NovaIsland.App.Services;
using NovaIsland.Core.Island;
using NovaIsland.Core.Logging;

namespace NovaIsland.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private FileLogger? _log;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instance = SingleInstance.TryAcquire();
        if (_instance is null)
        {
            SingleInstance.SignalExisting();
            Shutdown();
            return;
        }

        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NovaIsland", "logs");
        _log = new FileLogger(Path.Combine(folder, "nova.log"));
        _log.Info($"Starting NOVA Island {typeof(App).Assembly.GetName().Version}");

        DispatcherUnhandledException += OnDispatcherException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _log.Error("Unhandled exception", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => _log.Error("Unobserved task exception", args.Exception);

        var window = new IslandWindow(new IslandViewModel(), _log);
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
