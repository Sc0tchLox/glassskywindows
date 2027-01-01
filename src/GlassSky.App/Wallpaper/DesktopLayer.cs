using System.Windows;
using System.Windows.Interop;
using GlassSky.App.Interop;

namespace GlassSky.App.Wallpaper;

/// <summary>
/// Places a window behind the desktop icons. This relies on undocumented Explorer behaviour:
/// Windows 11 24H2+ keeps the icons inside Progman; earlier versions use a separate WorkerW.
/// </summary>
internal static class DesktopLayer
{
    public static bool Attach(Window window, System.Drawing.Rectangle screen)
    {
        var progman = Native.FindWindow("Progman", null);
        if (progman == 0) return false;
        Native.SendMessageTimeout(progman, 0x052C, 0xD, 0x1, 0, 1000, out _);

        var raised = (Native.GetWindowLongPtr(progman, Native.GWL_EXSTYLE) & (nint)Native.WS_EX_NOREDIRECTIONBITMAP) != 0;
        nint parent, after;
        if (raised)
        {
            parent = progman;
            after = Native.FindWindowEx(progman, 0, "SHELLDLL_DefView", null);
            if (after == 0) return false;
        }
        else
        {
            parent = ClassicWorker();
            after = 0;
            if (parent == 0) return false;
        }

        var hwnd = new WindowInteropHelper(window).Handle;
        var style = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_STYLE);
        Native.SetWindowLongPtr(hwnd, Native.GWL_STYLE, (nint)((style & ~Native.WS_POPUP) | Native.WS_CHILD));
        var ex = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE) | Native.WS_EX_TOOLWINDOW;
        if (raised) ex |= Native.WS_EX_LAYERED; // children of Progman are only drawn when layered
        Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, (nint)ex);
        if (raised) Native.SetLayeredWindowAttributes(hwnd, 0, 255, 2);

        if (Native.SetParent(hwnd, parent) == 0) return false;

        var origin = new Native.Point { X = screen.X, Y = screen.Y };
        Native.ScreenToClient(parent, ref origin);
        return Native.SetWindowPos(hwnd, after, origin.X, origin.Y, screen.Width, screen.Height,
            Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | (after == 0 ? Native.SWP_NOZORDER : 0));
    }

    private static nint ClassicWorker()
    {
        nint worker = 0;
        Native.EnumWindows((top, _) =>
        {
            if (Native.FindWindowEx(top, 0, "SHELLDLL_DefView", null) != 0)
                worker = Native.FindWindowEx(0, top, "WorkerW", null);
            return true;
        }, 0);
        return worker;
    }
}
