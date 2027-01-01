using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GlassSky.Core;
using Serilog;

namespace GlassSky.App;

public partial class SettingsWindow : Window
{
    private readonly AppContext _app;
    private bool _loading;

    internal SettingsWindow(AppContext app)
    {
        InitializeComponent();
        _app = app;
        Load();
    }

    private void Load()
    {
        _loading = true;
        var theme = _app.Themes.Current;
        ThemeBox.ItemsSource = _app.Themes.All;
        ThemeBox.SelectedItem = _app.Themes.All.FirstOrDefault(t => t.Name == theme.Name);
        ShowTheme(theme);

        WallpaperBox.IsChecked = _app.Modules.IsEnabled("wallpaper");
        var mode = _app.Settings.Get("wallpaper.mode") ?? "theme";
        ModeBox.SelectedItem = ModeBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == mode);
        FileText.Text = _app.Settings.Get("wallpaper.file") ?? "Ningún archivo elegido";
        BatteryBox.IsChecked = _app.Settings.Get("wallpaper.pauseOnBattery") != "false";

        DockBox.IsChecked = _app.Modules.IsEnabled("dock");
        SizeSlider.Value = double.TryParse(_app.Settings.Get("dock.iconSize"), CultureInfo.InvariantCulture, out var s) ? s : 40;
        ReserveBox.IsChecked = _app.Settings.Get("dock.reserveSpace") != "false";
        ReplaceBox.IsChecked = _app.Settings.Get("dock.replaceTaskbar") == "true";

        AutostartBox.IsChecked = Autostart.IsEnabled;
        _loading = false;
    }

    private void ShowTheme(Theme theme)
    {
        AccentBox.Text = theme.Accent;
        DockColorBox.Text = theme.DockColor;
        OpacitySlider.Value = theme.DockOpacity;
        RadiusSlider.Value = theme.CornerRadius;
        DarkBox.IsChecked = theme.IsDark;
        NameBox.Text = ThemeService.IsBuiltIn(theme.Name) ? "" : theme.Name;
        DeleteButton.IsEnabled = !ThemeService.IsBuiltIn(theme.Name);
    }

    private Theme Edited() => _app.Themes.Current with
    {
        Accent = AccentBox.Text.Trim(),
        DockColor = DockColorBox.Text.Trim(),
        DockOpacity = OpacitySlider.Value,
        CornerRadius = RadiusSlider.Value,
        IsDark = DarkBox.IsChecked == true,
    };

    private void OnThemeSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading && ThemeBox.SelectedItem is Theme theme) Try(() => _app.Themes.Apply(theme));
    }

    private void OnApplyTheme(object sender, RoutedEventArgs e) => Try(() => _app.Themes.Apply(Edited()));

    private void OnSaveTheme(object sender, RoutedEventArgs e) =>
        Try(() => _app.Themes.Save(Edited() with { Name = NameBox.Text.Trim() }));

    private void OnDeleteTheme(object sender, RoutedEventArgs e) =>
        Try(() => _app.Themes.Delete(_app.Themes.Current.Name));

    private void OnResetTheme(object sender, RoutedEventArgs e) =>
        Try(() => _app.Themes.Apply(ThemeService.BuiltIn[0]));

    private void OnWallpaperEnabled(object sender, RoutedEventArgs e) =>
        Try(() => _app.Modules.SetEnabled("wallpaper", WallpaperBox.IsChecked == true));

    private void OnModeSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ModeBox.SelectedItem is not ComboBoxItem item) return;
        Try(() => { _app.Settings.Set("wallpaper.mode", (string)item.Tag); _app.Wallpaper.Refresh(); });
    }

    private void OnChooseFile(object sender, RoutedEventArgs e)
    {
        var video = _app.Settings.Get("wallpaper.mode") == "video";
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = video ? "Vídeo|*.mp4;*.wmv;*.mov" : "Imagen|*.jpg;*.jpeg;*.png;*.bmp",
        };
        if (dialog.ShowDialog(this) != true) return;
        Try(() =>
        {
            _app.Settings.Set("wallpaper.mode", video ? "video" : "image");
            _app.Settings.Set("wallpaper.file", dialog.FileName);
            _app.Wallpaper.Refresh();
        });
    }

    private void OnBattery(object sender, RoutedEventArgs e) =>
        Try(() => _app.Settings.Set("wallpaper.pauseOnBattery", Flag(BatteryBox)));

    private void OnDockEnabled(object sender, RoutedEventArgs e) =>
        Try(() => _app.Modules.SetEnabled("dock", DockBox.IsChecked == true));

    private void OnApplySize(object sender, RoutedEventArgs e) =>
        DockSetting("dock.iconSize", SizeSlider.Value.ToString(CultureInfo.InvariantCulture));

    private void OnReserve(object sender, RoutedEventArgs e) => DockSetting("dock.reserveSpace", Flag(ReserveBox));

    private void OnReplace(object sender, RoutedEventArgs e) => DockSetting("dock.replaceTaskbar", Flag(ReplaceBox));

    private void DockSetting(string key, string value) =>
        Try(() => { _app.Settings.Set(key, value); _app.Dock.Refresh(); });

    private static string Flag(CheckBox box) => box.IsChecked == true ? "true" : "false";

    private void OnAutostartClick(object sender, RoutedEventArgs e) =>
        Try(() => Autostart.Set(AutostartBox.IsChecked == true));

    private void OnOpenLogsClick(object sender, RoutedEventArgs e) => Try(() =>
    {
        Directory.CreateDirectory(_app.LogDirectory);
        Process.Start(new ProcessStartInfo(_app.LogDirectory) { UseShellExecute = true });
    });

    private void Try(Action action)
    {
        try { action(); }
        catch (ArgumentException ex)
        {
            MessageBox.Show(this, ex.Message.Split(" (")[0] + ". Revisa los colores (#RRGGBB) y el nombre.", "GlassSky");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Settings action failed");
            MessageBox.Show(this, "No se pudo aplicar el cambio. Revisa los registros.", "GlassSky");
        }
        Load();
    }
}
