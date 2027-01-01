using System.Diagnostics;
using System.Runtime.InteropServices;
using GlassSky.App.Interop;
using GlassSky.Core;
using Serilog;

namespace GlassSky.App.Dock;

/// <summary>
/// Hides the Windows taskbar and always puts it back: on stop, on the next start,
/// and from a watchdog process if GlassSky dies.
/// </summary>
internal sealed class Taskbar(ISettingsStore settings)
{
    private const string StateKey = "taskbar.savedState";
    private const uint ABM_GETSTATE = 4, ABM_SETSTATE = 10;
    private const int ABS_AUTOHIDE = 1;
    private Process? _watchdog;

    public void Hide()
    {
        if (string.IsNullOrEmpty(settings.Get(StateKey)))
            settings.Set(StateKey, GetState().ToString());

        if (_watchdog is null or { HasExited: true })
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
            start.ArgumentList.Add("--restore-taskbar");
            start.ArgumentList.Add(Environment.ProcessId.ToString());
            start.ArgumentList.Add(settings.Get(StateKey)!);
            _watchdog = Process.Start(start);
        }

        SetState(ABS_AUTOHIDE);
        foreach (var window in Windows()) Native.ShowWindow(window, Native.SW_HIDE);
    }

    /// <summary>Does nothing unless GlassSky hid the taskbar earlier.</summary>
    public void Restore()
    {
        if (!int.TryParse(settings.Get(StateKey), out var state)) return;
        Show(state);
        settings.Set(StateKey, "");
    }

    public static void Watch(int processId, int state)
    {
        try { using var parent = Process.GetProcessById(processId); parent.WaitForExit(); }
        catch (ArgumentException) { /* already gone */ }
        Show(state);
    }

    private static void Show(int state)
    {
        SetState(state);
        foreach (var window in Windows()) Native.ShowWindow(window, Native.SW_SHOWNA);
        Log.Information("Windows taskbar restored");
    }

    private static IEnumerable<nint> Windows()
    {
        var primary = Native.FindWindow("Shell_TrayWnd", null);
        if (primary != 0) yield return primary;
        nint secondary = 0;
        while ((secondary = Native.FindWindowEx(0, secondary, "Shell_SecondaryTrayWnd", null)) != 0)
            yield return secondary;
    }

    private static Native.AppBarData Data() => new()
    {
        Size = Marshal.SizeOf<Native.AppBarData>(),
        Window = Native.FindWindow("Shell_TrayWnd", null),
    };

    private static int GetState()
    {
        var data = Data();
        return (int)Native.SHAppBarMessage(ABM_GETSTATE, ref data);
    }

    private static void SetState(int state)
    {
        var data = Data();
        data.Param = state;
        Native.SHAppBarMessage(ABM_SETSTATE, ref data);
    }
}
