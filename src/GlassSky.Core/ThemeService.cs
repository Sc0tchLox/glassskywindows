using System.Text.Json;
using System.Text.RegularExpressions;

namespace GlassSky.Core;

public sealed partial class ThemeService(ISettingsStore settings)
{
    private const string CurrentKey = "theme.current";
    private const string CustomKey = "theme.custom";

    public static IReadOnlyList<Theme> BuiltIn { get; } =
    [
        new("Noche boreal", true, "#5EEAD4", "#111827", 0.72, 22, "#07111F", "#0EA5A4", "#4F46E5", "#16A34A"),
        new("Atardecer", true, "#FB923C", "#2A1420", 0.72, 22, "#1B0B16", "#F97316", "#DB2777", "#7C3AED"),
        new("Bruma clara", false, "#2563EB", "#FFFFFF", 0.70, 22, "#E8EEF7", "#93C5FD", "#F9A8D4", "#A7F3D0"),
    ];

    public event Action? Changed;

    public Theme Current => Read<Theme>(CurrentKey) is { } theme && IsValid(theme) ? theme : BuiltIn[0];

    public IReadOnlyList<Theme> All => [.. BuiltIn, .. Custom];

    private List<Theme> Custom => (Read<List<Theme>>(CustomKey) ?? []).Where(IsValid).ToList();

    public void Apply(Theme theme)
    {
        if (!IsValid(theme)) throw new ArgumentException("Tema no válido", nameof(theme));
        settings.Set(CurrentKey, JsonSerializer.Serialize(theme));
        Changed?.Invoke();
    }

    /// <summary>Saves the theme under its name. Built-in names cannot be overwritten.</summary>
    public void Save(Theme theme)
    {
        if (!IsValid(theme)) throw new ArgumentException("Tema no válido", nameof(theme));
        if (IsBuiltIn(theme.Name)) throw new ArgumentException("Ese nombre es de un tema incluido", nameof(theme));
        var custom = Custom.Where(t => !Same(t.Name, theme.Name)).Append(theme).ToList();
        settings.Set(CustomKey, JsonSerializer.Serialize(custom));
        Apply(theme);
    }

    public void Delete(string name)
    {
        var custom = Custom.Where(t => !Same(t.Name, name)).ToList();
        settings.Set(CustomKey, JsonSerializer.Serialize(custom));
        if (Same(Current.Name, name)) Apply(BuiltIn[0]);
        else Changed?.Invoke();
    }

    public static bool IsBuiltIn(string name) => BuiltIn.Any(t => Same(t.Name, name));

    public static bool IsHexColor(string? value) => value is not null && Hex().IsMatch(value);

    private static bool IsValid(Theme t) =>
        !string.IsNullOrWhiteSpace(t.Name)
        && new[] { t.Accent, t.DockColor, t.Background, t.Aurora1, t.Aurora2, t.Aurora3 }.All(IsHexColor)
        && t.DockOpacity is >= 0.1 and <= 1
        && t.CornerRadius is >= 0 and <= 40;

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private T? Read<T>(string key) where T : class
    {
        var json = settings.Get(key);
        if (json is null) return null;
        try { return JsonSerializer.Deserialize<T>(json); }
        catch (JsonException) { return null; }
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex Hex();
}
