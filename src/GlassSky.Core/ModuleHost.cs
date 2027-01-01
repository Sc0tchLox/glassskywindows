namespace GlassSky.Core;

/// <summary>Starts and stops modules. A failing module never takes down the others.</summary>
public sealed class ModuleHost(
    IEnumerable<IModule> modules,
    ISettingsStore settings,
    Action<string, Exception> onError)
{
    private readonly List<IModule> _modules = modules.ToList();
    private readonly HashSet<string> _running = [];

    public bool IsRunning(string id) => _running.Contains(id);

    public bool IsEnabled(string id) => settings.Get(Key(id)) != "false";

    public void StartAll()
    {
        foreach (var module in _modules.Where(m => IsEnabled(m.Id)))
            Start(module);
    }

    public void StopAll()
    {
        foreach (var module in _modules)
            Stop(module);
    }

    public void SetEnabled(string id, bool enabled)
    {
        var module = _modules.Single(m => m.Id == id);
        settings.Set(Key(id), enabled ? "true" : "false");
        if (enabled) Start(module);
        else Stop(module);
    }

    private void Start(IModule module)
    {
        if (_running.Contains(module.Id)) return;
        try
        {
            module.Start();
            _running.Add(module.Id);
        }
        catch (Exception ex)
        {
            onError(module.Id, ex);
        }
    }

    private void Stop(IModule module)
    {
        if (!_running.Remove(module.Id)) return;
        try
        {
            module.Stop();
        }
        catch (Exception ex)
        {
            onError(module.Id, ex);
        }
    }

    private static string Key(string id) => $"module.{id}.enabled";
}
