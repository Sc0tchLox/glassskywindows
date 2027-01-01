using System.Windows.Interop;
using System.Windows.Threading;

namespace GlassSky.App.Interop;

/// <summary>Raises Changed after Explorer restarts or the monitor layout changes.</summary>
internal sealed class ShellEvents : IDisposable
{
    private const int WM_DISPLAYCHANGE = 0x7E;
    private readonly HwndSource _window;
    private readonly uint _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromSeconds(1.5) };

    public event Action? Changed;

    public ShellEvents()
    {
        // A hidden top-level window: message-only windows do not receive broadcasts.
        _window = new HwndSource(new HwndSourceParameters("GlassSky.Events") { Width = 0, Height = 0, WindowStyle = 0 });
        _window.AddHook(Hook);
        _debounce.Tick += (_, _) => { _debounce.Stop(); Changed?.Invoke(); };
    }

    private nint Hook(nint hwnd, int msg, nint w, nint l, ref bool handled)
    {
        if (msg == WM_DISPLAYCHANGE || (uint)msg == _taskbarCreated)
        {
            _debounce.Stop();
            _debounce.Start();
        }
        return 0;
    }

    public void Dispose()
    {
        _debounce.Stop();
        _window.Dispose();
    }
}
