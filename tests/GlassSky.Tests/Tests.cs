using GlassSky.Core;
using GlassSky.Data;

namespace GlassSky.Tests;

public sealed class Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private string Db => Path.Combine(_dir, "test.db");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Settings_survive_reopening_and_overwrite()
    {
        var store = new SqliteSettingsStore(Db);
        store.Set("theme", "a");
        store.Set("theme", "b");
        Assert.Equal("b", new SqliteSettingsStore(Db).Get("theme"));
        Assert.Null(store.Get("missing"));
    }

    [Fact]
    public void Failing_module_does_not_stop_the_others()
    {
        var errors = new List<string>();
        var good = new Fake("good");
        var host = new ModuleHost([new Fake("bad", fail: true), good],
            new SqliteSettingsStore(Db), (id, _) => errors.Add(id));

        host.StartAll();

        Assert.True(host.IsRunning("good"));
        Assert.False(host.IsRunning("bad"));
        Assert.Equal(["bad"], errors);
    }

    [Fact]
    public void Disabled_module_stays_off_after_restart()
    {
        var host = new ModuleHost([new Fake("pet")], new SqliteSettingsStore(Db), (_, _) => { });
        host.StartAll();
        host.SetEnabled("pet", false);
        Assert.False(host.IsRunning("pet"));

        var restarted = new ModuleHost([new Fake("pet")], new SqliteSettingsStore(Db), (_, _) => { });
        restarted.StartAll();
        Assert.False(restarted.IsRunning("pet"));
    }

    private sealed class Fake(string id, bool fail = false) : IModule
    {
        public string Id => id;
        public void Start()
        {
            if (fail) throw new InvalidOperationException("boom");
        }
        public void Stop() { }
    }
}

public sealed class Phase3Tests
{
    private sealed class Memory : ISettingsStore
    {
        private readonly Dictionary<string, string> _values = [];
        public string? Get(string key) => _values.GetValueOrDefault(key);
        public void Set(string key, string value) => _values[key] = value;
    }

    [Fact]
    public void Custom_theme_is_saved_applied_and_deleted()
    {
        var store = new Memory();
        var themes = new ThemeService(store);
        themes.Save(ThemeService.BuiltIn[0] with { Name = "Mío", Accent = "#112233" });

        Assert.Equal("#112233", new ThemeService(store).Current.Accent);
        Assert.Equal(4, themes.All.Count);

        themes.Delete("Mío");
        Assert.Equal(ThemeService.BuiltIn[0], themes.Current);
        Assert.Equal(3, themes.All.Count);
    }

    [Fact]
    public void Invalid_or_built_in_themes_are_rejected()
    {
        var themes = new ThemeService(new Memory());
        Assert.Throws<ArgumentException>(() => themes.Save(ThemeService.BuiltIn[0]));
        Assert.Throws<ArgumentException>(() => themes.Apply(ThemeService.BuiltIn[0] with { Accent = "red" }));
    }

    [Fact]
    public void Corrupt_data_falls_back_to_defaults()
    {
        var store = new Memory();
        store.Set("theme.current", "{oops");
        store.Set("dock.pinned", "{oops");
        Assert.Equal(ThemeService.BuiltIn[0], new ThemeService(store).Current);
        Assert.Empty(new PinnedApps(store).All);
    }

    [Fact]
    public void Dock_merges_pinned_and_running_apps()
    {
        var pins = new PinnedApps(new Memory());
        pins.Add(new("B", @"C:\b.lnk", @"C:\b.exe"));
        pins.Add(new("A", @"C:\a.exe", @"C:\a.exe"));
        pins.Move(@"C:\a.exe", -1);

        var items = DockLayout.Build(pins.All,
            [new(1, "one", @"C:\B.EXE"), new(2, "two", @"C:\c.exe"), new(3, "three", @"C:\c.exe")]);

        Assert.Equal([@"C:\a.exe", @"C:\b.lnk", @"C:\c.exe"], items.Select(i => i.Path));
        Assert.Empty(items[0].Windows);
        Assert.Single(items[1].Windows);
        Assert.Equal(2, items[2].Windows.Count);
        Assert.False(items[2].Pinned);
    }
}
