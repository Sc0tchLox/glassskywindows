using System.Runtime.InteropServices;
using GlassSky.App.Interop;

namespace GlassSky.App.Dock;

/// <summary>Reserves a strip at the bottom of a screen so maximised windows do not cover the dock.</summary>
internal sealed class AppBar(nint window) : IDisposable
{
    private const uint ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3, ABE_BOTTOM = 3;
    private bool _registered;
    private int _height;

    /// <summary>Returns the bottom edge of the reserved strip.</summary>
    public int Reserve(System.Drawing.Rectangle screen, int height)
    {
        var data = new Native.AppBarData { Size = Marshal.SizeOf<Native.AppBarData>(), Window = window };
        if (!_registered)
        {
            data.CallbackMessage = Native.RegisterWindowMessage("GlassSky.AppBar");
            _registered = Native.SHAppBarMessage(ABM_NEW, ref data) != 0;
        }

        data.Edge = ABE_BOTTOM;
        data.Rect = new() { Left = screen.Left, Right = screen.Right, Top = screen.Bottom - height, Bottom = screen.Bottom };
        Native.SHAppBarMessage(ABM_QUERYPOS, ref data);
        data.Rect.Top = data.Rect.Bottom - height;
        if (height != _height) Native.SHAppBarMessage(ABM_SETPOS, ref data);
        _height = height;
        return data.Rect.Bottom;
    }

    public void Dispose()
    {
        if (!_registered) return;
        var data = new Native.AppBarData { Size = Marshal.SizeOf<Native.AppBarData>(), Window = window };
        Native.SHAppBarMessage(ABM_REMOVE, ref data);
        _registered = false;
    }
}
