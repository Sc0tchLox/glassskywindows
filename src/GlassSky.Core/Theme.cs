namespace GlassSky.Core;

/// <summary>Colours are "#RRGGBB". Aurora colours drive the animated wallpaper.</summary>
public sealed record Theme(
    string Name,
    bool IsDark,
    string Accent,
    string DockColor,
    double DockOpacity,
    double CornerRadius,
    string Background,
    string Aurora1,
    string Aurora2,
    string Aurora3);
