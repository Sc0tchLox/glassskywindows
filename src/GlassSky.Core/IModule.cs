namespace GlassSky.Core;

/// <summary>A feature that can be switched on and off independently.</summary>
public interface IModule
{
    string Id { get; }
    void Start();
    void Stop();
}
