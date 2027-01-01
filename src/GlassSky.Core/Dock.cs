using System.Text.Json;

namespace GlassSky.Core;

/// <param name="Path">File to launch (.exe or .lnk).</param>
/// <param name="Target">Executable used to match running windows.</param>
public sealed record PinnedApp(string Name, string Path, string Target);

public sealed record AppWindow(nint Handle, string Title, string ExePath);

public sealed record DockItem(string Name, string Path, string Target, bool Pinned, IReadOnlyList<AppWindow> Windows);

public sealed class PinnedApps(ISettingsStore settings)
{
    private const string Key = "dock.pinned";

    public IReadOnlyList<PinnedApp> All
    {
        get
        {
            var json = settings.Get(Key);
            if (json is null) return [];
            try { return JsonSerializer.Deserialize<List<PinnedApp>>(json) ?? []; }
            catch (JsonException) { return []; }
        }
    }

    public void Add(PinnedApp app)
    {
        if (All.Any(a => Same(a.Path, app.Path))) return;
        Write([.. All, app]);
    }

    public void Remove(string path) => Write(All.Where(a => !Same(a.Path, path)).ToList());

    public void Move(string path, int offset)
    {
        var list = All.ToList();
        var index = list.FindIndex(a => Same(a.Path, path));
        if (index < 0) return;
        var app = list[index];
        list.RemoveAt(index);
        list.Insert(Math.Clamp(index + offset, 0, list.Count), app);
        Write(list);
    }

    private void Write(List<PinnedApp> apps) => settings.Set(Key, JsonSerializer.Serialize(apps));

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}

public static class DockLayout
{
    /// <summary>Pinned apps first in their order, then other running apps grouped by executable.</summary>
    public static IReadOnlyList<DockItem> Build(IReadOnlyList<PinnedApp> pinned, IReadOnlyList<AppWindow> windows)
    {
        var groups = windows
            .GroupBy(w => w.ExePath, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var items = new List<DockItem>();

        foreach (var app in pinned)
        {
            var running = groups.Remove(app.Target, out var found) ? found : [];
            items.Add(new DockItem(app.Name, app.Path, app.Target, true, running));
        }

        foreach (var window in windows)
        {
            if (!groups.Remove(window.ExePath, out var found)) continue;
            var name = System.IO.Path.GetFileNameWithoutExtension(window.ExePath.Replace('\\', '/'));
            items.Add(new DockItem(name, window.ExePath, window.ExePath, false, found));
        }

        return items;
    }
}
