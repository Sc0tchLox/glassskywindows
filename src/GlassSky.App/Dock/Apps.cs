using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GlassSky.App.Interop;
using GlassSky.Core;
using Serilog;

namespace GlassSky.App.Dock;

internal static class Apps
{
    private static readonly Dictionary<string, ImageSource?> Icons = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The windows the Windows taskbar would show.</summary>
    public static List<AppWindow> OpenWindows()
    {
        var result = new List<AppWindow>();
        Native.EnumWindows((window, _) =>
        {
            if (!Native.IsWindowVisible(window)) return true;
            var ex = (long)Native.GetWindowLongPtr(window, Native.GWL_EXSTYLE);
            var appWindow = (ex & Native.WS_EX_APPWINDOW) != 0;
            if (!appWindow && ((ex & Native.WS_EX_TOOLWINDOW) != 0 || Native.GetWindow(window, 4) != 0)) return true;
            if (Native.DwmGetWindowAttribute(window, 14, out var cloaked, 4) == 0 && cloaked != 0) return true;

            var title = new StringBuilder(256);
            Native.GetWindowText(window, title, title.Capacity);
            if (title.Length == 0) return true;

            Native.GetWindowThreadProcessId(window, out var pid);
            if (pid == Environment.ProcessId && !appWindow && title.ToString() == "GlassSky Dock") return true;
            if (ExePath(pid) is { } path) result.Add(new AppWindow(window, title.ToString(), path));
            return true;
        }, 0);
        return result;
    }

    public static PinnedApp? CreatePin(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension == ".exe") return new PinnedApp(Path.GetFileNameWithoutExtension(path), path, path);
        if (extension != ".lnk") return null;
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            string target = shell.CreateShortcut(path).TargetPath;
            return new PinnedApp(Path.GetFileNameWithoutExtension(path), path, target.Length > 0 ? target : path);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not read shortcut {Path}", path);
            return null;
        }
    }

    public static ImageSource? Icon(string path)
    {
        if (Icons.TryGetValue(path, out var cached)) return cached;
        ImageSource? image = null;
        try
        {
            Native.SHCreateItemFromParsingName(path, 0, typeof(Native.IShellItemImageFactory).GUID, out var factory);
            if (factory.GetImage(new Native.Size { Width = 128, Height = 128 }, 0x4, out var bitmap) == 0)
            {
                try
                {
                    image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    image.Freeze();
                }
                finally { Native.DeleteObject(bitmap); }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "No icon for {Path}", path);
        }
        return Icons[path] = image;
    }

    private static string? ExePath(uint processId)
    {
        var process = Native.OpenProcess(0x1000, false, processId);
        if (process == 0) return null;
        try
        {
            var name = new StringBuilder(1024);
            var size = name.Capacity;
            return Native.QueryFullProcessImageName(process, 0, name, ref size) ? name.ToString() : null;
        }
        finally { Native.CloseHandle(process); }
    }
}
