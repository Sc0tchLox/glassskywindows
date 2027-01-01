using System.Windows.Threading;
using GlassSky.App.Interop;
using GlassSky.Core;
using Serilog;
using Forms = System.Windows.Forms;

namespace GlassSky.App.Wallpaper;

internal sealed class WallpaperModule(ISettingsStore settings, ThemeService themes) : IModule
{
    private readonly List<WallpaperWindow> _windows = [];
    private DispatcherTimer? _timer;

    public string Id => "wallpaper";

    public void Start()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => UpdatePause();
        _timer.Start();
        Create();
    }

    public void Stop()
    {
        _timer?.Stop();
        Close();
    }

    public void Refresh()
    {
        if (_timer is null || !_timer.IsEnabled) return;
        Close();
        Create();
    }

    private void Create()
    {
        var mode = settings.Get("wallpaper.mode") ?? "theme";
        var file = settings.Get("wallpaper.file");
        foreach (var screen in Forms.Screen.AllScreens)
        {
            var window = new WallpaperWindow(themes.Current, mode, file);
            window.Show();
            if (!DesktopLayer.Attach(window, screen.Bounds))
            {
                // Never leave a normal window covering the desktop.
                window.Close();
                Log.Warning("Could not attach the wallpaper behind the desktop icons");
                return;
            }
            _windows.Add(window);
        }
        Log.Information("Wallpaper shown on {Count} screen(s)", _windows.Count);
    }

    private void Close()
    {
        foreach (var window in _windows)
        {
            try { window.Close(); }
            catch (Exception ex) { Log.Warning(ex, "Could not close a wallpaper window"); }
        }
        _windows.Clear();
    }

    private void UpdatePause()
    {
        var onBattery = settings.Get("wallpaper.pauseOnBattery") != "false"
            && Forms.SystemInformation.PowerStatus.PowerLineStatus == Forms.PowerLineStatus.Offline;
        var paused = onBattery || Native.IsFullScreenAppActive();
        foreach (var window in _windows) window.SetPaused(paused);
    }
}
