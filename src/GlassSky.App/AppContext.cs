using GlassSky.App.Dock;
using GlassSky.App.Wallpaper;
using GlassSky.Core;

namespace GlassSky.App;

internal sealed record AppContext(
    ISettingsStore Settings,
    ThemeService Themes,
    ModuleHost Modules,
    WallpaperModule Wallpaper,
    DockModule Dock,
    string LogDirectory);
