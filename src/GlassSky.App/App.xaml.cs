using System.Windows;
using GlassSky.Core;
using GlassSky.Data;
using Serilog;

namespace GlassSky.App;

public partial class App : Application
{
    private Mutex? _instance;
    private TrayIcon? _tray;
    private ModuleHost? _modules;
    private SettingsWindow? _settingsWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var smokeTest = e.Args.Contains("--smoke-test");

        _instance = new Mutex(true, @"Local\GlassSky.SingleInstance", out var isFirst);
        if (!isFirst)
        {
            Shutdown();
            return;
        }

        var dataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlassSky");
        var logDir = Path.Combine(dataDir, "logs");

        Log.Logger = new LoggerConfiguration()
            .WriteTo.File(Path.Combine(logDir, "glasssky-.log"),
                rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7)
            .CreateLogger();

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "Unhandled UI error");
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            Log.Fatal(args.ExceptionObject as Exception, "Fatal error");
            Log.CloseAndFlush();
        };

        try
        {
            var settings = new SqliteSettingsStore(Path.Combine(dataDir, "glasssky.db"));
            _modules = new ModuleHost([], settings,
                (id, ex) => Log.Error(ex, "Module {Module} failed", id));
            _modules.StartAll();
            _tray = new TrayIcon(() => ShowSettings(logDir), Shutdown);
            Log.Information("GlassSky started");

            if (smokeTest)
            {
                ShowSettings(logDir);
                _ = Dispatcher.InvokeAsync(() => Shutdown(), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Startup failed");
            if (!smokeTest)
                MessageBox.Show($"GlassSky no pudo arrancar.\nRevisa los registros en {logDir}", "GlassSky");
            Shutdown(1);
        }
    }

    private void ShowSettings(string logDir)
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(logDir);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _modules?.StopAll();
        _tray?.Dispose();
        _instance?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
