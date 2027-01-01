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
