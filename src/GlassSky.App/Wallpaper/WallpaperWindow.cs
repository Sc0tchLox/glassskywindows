using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using GlassSky.Core;
using Serilog;

namespace GlassSky.App.Wallpaper;

internal sealed class WallpaperWindow : Window
{
    private readonly List<(AnimationClock Clock, TranslateTransform Target)> _clocks = [];
    private MediaElement? _video;
    private bool _paused;

    public WallpaperWindow(Theme theme, string mode, string? file)
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Width = 100;
        Height = 100;

        try
        {
            if (mode == "image" && File.Exists(file)) Content = Image(file);
            else if (mode == "video" && File.Exists(file)) Content = Video(file, theme);
            else Content = Aurora(theme);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not load wallpaper file {File}", file);
            Content = Aurora(theme);
        }
    }

    public void SetPaused(bool paused)
    {
        if (paused == _paused) return;
        _paused = paused;
        foreach (var (clock, _) in _clocks)
        {
            if (paused) clock.Controller?.Pause();
            else clock.Controller?.Resume();
        }
        if (paused) _video?.Pause();
        else _video?.Play();
    }

    protected override void OnClosed(EventArgs e)
    {
        foreach (var (clock, _) in _clocks) clock.Controller?.Stop();
        _video?.Close();
        base.OnClosed(e);
    }

    private static UIElement Image(string file)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(file);
        bitmap.EndInit();
        bitmap.Freeze();
        return new System.Windows.Controls.Image { Source = bitmap, Stretch = Stretch.UniformToFill };
    }

    private UIElement Video(string file, Theme theme)
    {
        _video = new MediaElement
        {
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Manual,
            IsMuted = true,
            Stretch = Stretch.UniformToFill,
            Source = new Uri(file),
        };
        _video.MediaEnded += (_, _) => { _video.Position = TimeSpan.Zero; _video.Play(); };
        _video.MediaFailed += (_, e) =>
        {
            Log.Warning(e.ErrorException, "Video wallpaper failed: {File}", file);
            _video = null;
            Content = Aurora(theme);
        };
        _video.Play();
        return _video;
    }

    /// <summary>Original animated wallpaper: three soft lights drifting over the theme colour.</summary>
    private UIElement Aurora(Theme theme)
    {
        var canvas = new Canvas { Width = 1600, Height = 900, Background = Brush(theme.Background) };
        AddLight(canvas, theme.Aurora1, -200, -250, 320, 120, 23);
        AddLight(canvas, theme.Aurora2, 700, -100, -260, 220, 31);
        AddLight(canvas, theme.Aurora3, 250, 350, 380, -160, 27);
        return new Viewbox { Stretch = Stretch.UniformToFill, Child = canvas, ClipToBounds = true };
    }

    private void AddLight(Canvas canvas, string color, double x, double y, double dx, double dy, int seconds)
    {
        var c = (Color)ColorConverter.ConvertFromString(color);
        var brush = new RadialGradientBrush(Color.FromArgb(190, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B));
        var move = new TranslateTransform();
        var light = new Ellipse { Width = 1100, Height = 900, Fill = brush, RenderTransform = move };
        Canvas.SetLeft(light, x);
        Canvas.SetTop(light, y);
        canvas.Children.Add(light);
        Drift(move, TranslateTransform.XProperty, dx, seconds);
        Drift(move, TranslateTransform.YProperty, dy, seconds + 6);
    }

    private void Drift(TranslateTransform target, DependencyProperty property, double distance, int seconds)
    {
        var animation = new DoubleAnimation(0, distance, TimeSpan.FromSeconds(seconds))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        Timeline.SetDesiredFrameRate(animation, 24);
        var clock = animation.CreateClock();
        target.ApplyAnimationClock(property, clock);
        _clocks.Add((clock, target));
    }

    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
}
