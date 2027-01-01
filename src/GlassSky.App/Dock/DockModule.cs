using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GlassSky.App.Interop;
using GlassSky.Core;
using Forms = System.Windows.Forms;

namespace GlassSky.App.Dock;

internal sealed record DockOptions(Action OpenSettings, Action Exit)
{
    public double IconSize { get; init; } = 40;
}

internal sealed class DockModule(ISettingsStore settings, ThemeService themes, DockOptions options) : IModule
{
    private readonly Taskbar _taskbar = new(settings);
    private readonly PinnedApps _pins = new(settings);
    private DockWindow? _window;
    private AppBar? _appBar;
    private DispatcherTimer? _timer;

    public string Id => "dock";

    public void Start()
    {
        Create();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    public void Stop()
    {
        _timer?.Stop();
        _timer = null;
        Close();
        _taskbar.Restore();
    }

    public void Refresh()
    {
        if (_timer is null) return;
        Close();
        Create();
    }

    private void Create()
    {
        if (settings.Get("dock.replaceTaskbar") == "true") _taskbar.Hide();
        else _taskbar.Restore();

        var size = double.TryParse(settings.Get("dock.iconSize"), System.Globalization.CultureInfo.InvariantCulture, out var s)
            ? Math.Clamp(s, 24, 64) : 40;
        _window = new DockWindow(themes.Current, _pins, options with { IconSize = size });
        _window.Update(Apps.OpenWindows());
        _window.Show();
        if (settings.Get("dock.reserveSpace") != "false")
            _appBar = new AppBar(new WindowInteropHelper(_window).Handle);
        _window.SizeChanged += (_, _) => Position();
        Position();
    }

    private void Close()
    {
        _appBar?.Dispose();
        _appBar = null;
        _window?.Close();
        _window = null;
    }

    private void Tick()
    {
        if (_window is null) return;
        var fullScreen = Native.IsFullScreenAppActive();
        _window.Visibility = fullScreen ? System.Windows.Visibility.Hidden : System.Windows.Visibility.Visible;
        if (fullScreen) return;

        // Explorer can show the taskbar again on its own.
        if (settings.Get("dock.replaceTaskbar") == "true") _taskbar.Hide();
        _window.Update(Apps.OpenWindows());
        Position();
    }

    private void Position()
    {
        if (_window is null || Forms.Screen.PrimaryScreen is not { } screen) return;
        var hwnd = new WindowInteropHelper(_window).Handle;
        if (!Native.GetWindowRect(hwnd, out var rect)) return;
        int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;

        var bottom = _appBar?.Reserve(screen.Bounds, height)
            ?? (settings.Get("dock.replaceTaskbar") == "true" ? screen.Bounds.Bottom : screen.WorkingArea.Bottom);
        var x = screen.Bounds.Left + (screen.Bounds.Width - width) / 2;
        Native.SetWindowPos(hwnd, -1, x, bottom - height, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }
}
