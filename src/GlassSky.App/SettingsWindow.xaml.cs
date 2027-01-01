using System.Diagnostics;
using System.Windows;
using Serilog;

namespace GlassSky.App;

public partial class SettingsWindow : Window
{
    private readonly string _logDir;

    public SettingsWindow(string logDir)
    {
        InitializeComponent();
        _logDir = logDir;
        AutostartBox.IsChecked = Autostart.IsEnabled;
    }

    private void OnAutostartClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Autostart.Set(AutostartBox.IsChecked == true);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not change autostart");
            MessageBox.Show(this, "No se pudo cambiar el arranque con Windows.", "GlassSky");
        }
        AutostartBox.IsChecked = Autostart.IsEnabled;
    }

    private void OnOpenLogsClick(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_logDir);
        Process.Start(new ProcessStartInfo(_logDir) { UseShellExecute = true });
    }
}
