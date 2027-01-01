namespace GlassSky.Core;

public interface ISettingsStore
{
    string? Get(string key);
    void Set(string key, string value);
}
