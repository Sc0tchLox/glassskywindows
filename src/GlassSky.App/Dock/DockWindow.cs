using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using GlassSky.App.Interop;
using GlassSky.Core;
using Serilog;

namespace GlassSky.App.Dock;

internal sealed class DockWindow : Window
{
    private readonly Theme _theme;
    private readonly PinnedApps _pins;
    private readonly DockOptions _options;
    private readonly StackPanel _items = new() { Orientation = Orientation.Horizontal };
    private readonly TextBlock _clock = new() { FontSize = 14, TextAlignment = TextAlignment.Center };
    private string _signature = "";
    private nint _cycle;

    public DockWindow(Theme theme, PinnedApps pins, DockOptions options)
    {
        _theme = theme;
        _pins = pins;
        _options = options;

        Title = "GlassSky Dock";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        AllowDrop = true;

        var color = (Color)ColorConverter.ConvertFromString(theme.DockColor);
        color.A = (byte)(theme.DockOpacity * 255);
        var foreground = theme.IsDark ? Brushes.White : Brushes.Black;
        _clock.Foreground = foreground;

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Glyph("\uE71D", "Menú de inicio", () => Native.PressWindowsShortcut()));
        row.Children.Add(_items);
        row.Children.Add(Glyph("\uE9E9", "Ajustes rápidos (red y volumen)", () => Native.PressWindowsShortcut(0x41)));
        var clock = Flat(_clock, "Calendario y notificaciones", () => Native.PressWindowsShortcut(0x4E));
        row.Children.Add(clock);
        row.Children.Add(Glyph("\uE713", "Ajustes de GlassSky", options.OpenSettings));

        Content = new Border
        {
            Margin = new Thickness(8),
            Padding = new Thickness(10, 8, 10, 6),
            CornerRadius = new CornerRadius(theme.CornerRadius),
            Background = new SolidColorBrush(color),
            BorderBrush = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Child = row,
        };

        var menu = new ContextMenu();
        menu.Items.Add(Item("Ajustes de GlassSky", options.OpenSettings));
        menu.Items.Add(Item("Salir de GlassSky", options.Exit));
        ContextMenu = menu;

        Drop += OnDrop;
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var ex = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
            // Not activating keeps the clicked app in the foreground, so a second click can minimise it.
            Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE,
                (nint)(ex | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE));
        };
    }

    public void Update(IReadOnlyList<AppWindow> windows)
    {
        _clock.Text = $"{DateTime.Now:HH:mm}\n{DateTime.Now:dd/MM}";
        var items = DockLayout.Build(_pins.All, windows);
        var signature = string.Join("|", items.Select(i =>
            $"{i.Path}:{i.Pinned}:{string.Join(",", i.Windows.Select(w => w.Handle))}"));
        if (signature == _signature) return;
        _signature = signature;

        _items.Children.Clear();
        foreach (var item in items) _items.Children.Add(AppButton(item));
    }

    private Button AppButton(DockItem item)
    {
        var size = _options.IconSize;
        var icon = new Image { Width = size, Height = size, Source = Apps.Icon(item.Path) };
        var dot = new Ellipse
        {
            Width = 5, Height = 5, Margin = new Thickness(0, 3, 0, 0),
            Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_theme.Accent)),
            Visibility = item.Windows.Count > 0 ? Visibility.Visible : Visibility.Hidden,
        };
        var stack = new StackPanel();
        stack.Children.Add(icon);
        stack.Children.Add(dot);

        var button = Flat(stack, item.Name, () => Activate(item));
        var scale = new ScaleTransform(1, 1);
        icon.RenderTransform = scale;
        icon.RenderTransformOrigin = new Point(0.5, 1);
        button.MouseEnter += (_, _) => Zoom(scale, 1.18);
        button.MouseLeave += (_, _) => Zoom(scale, 1);
        button.ContextMenu = Menu(item);
        return button;
    }

    private ContextMenu Menu(DockItem item)
    {
        var menu = new ContextMenu();
        foreach (var window in item.Windows)
            menu.Items.Add(Item(window.Title, () => Focus(window.Handle)));
        if (item.Windows.Count > 0) menu.Items.Add(new Separator());

        // Store apps share a host process, which cannot be pinned or launched on its own.
        var hosted = item.Path.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
        if (!hosted) menu.Items.Add(Item("Abrir otra ventana", () => Launch(item.Path)));
        if (item.Pinned)
        {
            menu.Items.Add(Item("Mover a la izquierda", () => Change(() => _pins.Move(item.Path, -1))));
            menu.Items.Add(Item("Mover a la derecha", () => Change(() => _pins.Move(item.Path, 1))));
            menu.Items.Add(Item("Quitar del dock", () => Change(() => _pins.Remove(item.Path))));
        }
        else if (!hosted && Apps.CreatePin(item.Path) is { } pin)
        {
            menu.Items.Add(Item("Mantener en el dock", () => Change(() => _pins.Add(pin))));
        }
        if (item.Windows.Count > 0)
            menu.Items.Add(Item("Cerrar", () =>
            {
                foreach (var w in item.Windows) Native.PostMessage(w.Handle, Native.WM_CLOSE, 0, 0);
            }));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Ajustes de GlassSky", _options.OpenSettings));
        menu.Items.Add(Item("Salir de GlassSky", _options.Exit));
        return menu;
    }

    private void Activate(DockItem item)
    {
        if (item.Windows.Count == 0) { Launch(item.Path); return; }
        var foreground = Native.GetForegroundWindow();
        var index = item.Windows.ToList().FindIndex(w => w.Handle == foreground);
        if (index < 0)
        {
            var last = item.Windows.FirstOrDefault(w => w.Handle == _cycle) ?? item.Windows[0];
            Focus(last.Handle);
        }
        else if (item.Windows.Count == 1) Native.ShowWindow(foreground, Native.SW_MINIMIZE);
        else Focus(item.Windows[(index + 1) % item.Windows.Count].Handle);
    }

    private void Focus(nint window)
    {
        if (Native.IsIconic(window)) Native.ShowWindow(window, Native.SW_RESTORE);
        Native.SetForegroundWindow(window);
        _cycle = window;
    }

    private void Launch(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not launch {Path}", path);
            MessageBox.Show($"No se pudo abrir {path}", "GlassSky");
        }
    }

    private void Change(Action change)
    {
        change();
        _signature = "";
        Update(Apps.OpenWindows());
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        Change(() =>
        {
            foreach (var file in files)
                if (Apps.CreatePin(file) is { } pin) _pins.Add(pin);
        });
    }

    private Button Glyph(string glyph, string tip, Action action) => Flat(new TextBlock
    {
        Text = glyph,
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
        FontSize = 20,
        Foreground = _theme.IsDark ? Brushes.White : Brushes.Black,
    }, tip, action);

    private static Button Flat(UIElement content, string tip, Action action)
    {
        // A template without chrome, so only the content is drawn.
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        var surface = new FrameworkElementFactory(typeof(Border));
        surface.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        surface.SetValue(Border.PaddingProperty, new Thickness(7, 2, 7, 2));
        presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        surface.AppendChild(presenter);

        var button = new Button
        {
            Content = content,
            ToolTip = tip,
            Focusable = false,
            Cursor = Cursors.Hand,
            Template = new ControlTemplate(typeof(Button)) { VisualTree = surface },
        };
        button.Click += (_, _) => action();
        return button;
    }

    private static MenuItem Item(string header, Action action)
    {
        var item = new MenuItem { Header = header.Replace("_", "__") };
        item.Click += (_, _) => action();
        return item;
    }

    private static void Zoom(ScaleTransform scale, double to)
    {
        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(120));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }
}
