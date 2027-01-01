using System.Windows;
using GlassSky.App.Dock;
using GlassSky.App.Interop;
using GlassSky.App.Wallpaper;
using GlassSky.Core;
using GlassSky.Data;
using Serilog;

namespace GlassSky.App;

public partial class App : Application
{
    private Mutex? _instance;
    private TrayIcon? _tray;
    private ModuleHost? _modules;
    private AppContext? _context;
    private ShellEvents? _events;
    private SettingsWindow? _settingsWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Watchdog mode: wait for the main process and put the taskbar back.
        if (e.Args is ["--restore-taskbar", var pid, var state])
        {
            Taskbar.Watch(int.Parse(pid), int.Parse(state));
            Shutdown();
            return;
        }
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
            var themes = new ThemeService(settings);
            var wallpaper = new WallpaperModule(settings, themes);
            var dock = new DockModule(settings, themes, new DockOptions(() => ShowSettings(), () => Shutdown()));
            _modules = new ModuleHost([wallpaper, dock], settings,
                (id, ex) => Log.Error(ex, "Module {Module} failed", id));
            _context = new AppContext(settings, themes, _modules, wallpaper, dock, logDir);

            // If a previous run ended without restoring the taskbar, do it now.
            if (!_modules.IsEnabled(dock.Id) || settings.Get("dock.replaceTaskbar") != "true")
                new Taskbar(settings).Restore();

            ApplyThemeMode(themes.Current);
            _modules.StartAll();
            themes.Changed += () =>
            {
                ApplyThemeMode(themes.Current);
                wallpaper.Refresh();
                dock.Refresh();
            };
            _events = new ShellEvents();
            _events.Changed += () =>
            {
                try { wallpaper.Refresh(); dock.Refresh(); }
                catch (Exception ex) { Log.Error(ex, "Could not rebuild the desktop"); }
            };
            _tray = new TrayIcon(ShowSettings, Shutdown);
            Log.Information("GlassSky started");

            if (smokeTest) RunSmokeTest();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Startup failed");
            if (!smokeTest)
                MessageBox.Show($"GlassSky no pudo arrancar.\nRevisa los registros en {logDir}", "GlassSky");
            Shutdown(1);
        }
    }

    private void ShowSettings()
    {
        if (_context is null) return;
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_context);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private static void ApplyThemeMode(Theme theme) =>
        Current.ThemeMode = theme.IsDark ? ThemeMode.Dark : ThemeMode.Light;

    /// <summary>Used by CI: run everything for a while (a screenshot is taken), then exit.</summary>
    private async void RunSmokeTest()
    {
        try
        {
            await Task.Delay(6000);
            _context!.Settings.Set("dock.replaceTaskbar", "true");
            _context.Dock.Refresh();
            await Task.Delay(8000);
            ShowSettings();
            await Task.Delay(6000);
            _context.Settings.Set("dock.replaceTaskbar", "false");
            Shutdown();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Smoke test failed");
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _events?.Dispose();
        _modules?.StopAll();
        _tray?.Dispose();
        _instance?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
