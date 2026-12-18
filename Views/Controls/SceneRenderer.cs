using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Services;

namespace NullWave.Views.Controls;

/// <summary>One shared 20 fps clock for the live scenes (W12/W13). It runs only while a scene needs it: motion or music
/// reaction is on, the effects level allows it, and the window is not minimized. It also keeps the smoothed music level.</summary>
public static class SceneClock
{
    private static readonly Stopwatch Watch = Stopwatch.StartNew();
    private static DispatcherTimer? _timer;
    private static int _users;

    public static double Seconds => Watch.Elapsed.TotalSeconds;
    public static event Action? Ticked;

    /// <summary>A scene view calls this when it appears; the first one starts the shared 50 ms timer that animates all scenes.</summary>
    public static void Acquire()
    {
        if (++_users != 1) return;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(50), DispatcherPriority.Background, (_, _) => Tick());
        _timer.Start();
    }

    /// <summary>A scene view calls this when it goes away; the last one stops the timer.</summary>
    public static void Release()
    {
        if (--_users > 0) return;
        _users = 0;
        _timer?.Stop();
        _timer = null;
    }

    private static void Tick()
    {
        var wallpaper = WallpaperService.Instance;
        // 0.5 (the middle) when nothing plays, so a scene is neither dimmed nor brightened. Falls slowly, rises at once.
        var target = wallpaper.LevelProvider?.Invoke() ?? 0.5;
        wallpaper.Level = Math.Max(target, wallpaper.Level * 0.85);
        Ticked?.Invoke();
    }
}

/// <summary>Draws a <see cref="SceneData"/> scene (W9): gradients, soft blobs and stars, coloured from the theme's accents.</summary>
public sealed class SceneRenderer : Control
{
    public static readonly StyledProperty<SceneData?> DataProperty = AvaloniaProperty.Register<SceneRenderer, SceneData?>(nameof(Data));
    /// <summary>True for the real background; gallery tiles stay still.</summary>
    public static readonly StyledProperty<bool> LiveProperty = AvaloniaProperty.Register<SceneRenderer, bool>(nameof(Live));

    private bool _clockOn;
    // The points of a layer depend only on its seed and count, so they are made once per scene, not every frame.
    private readonly System.Collections.Generic.Dictionary<SceneLayer, System.Collections.Generic.IReadOnlyList<(double X, double Y, double Phase)>> _points = new();

    private System.Collections.Generic.IReadOnlyList<(double X, double Y, double Phase)> PointsOf(SceneLayer layer)
    {
        if (!_points.TryGetValue(layer, out var points)) _points[layer] = points = SceneData.Points(layer.Seed, layer.Count);
        return points;
    }

    static SceneRenderer()
    {
        AffectsRender<SceneRenderer>(DataProperty);
        DataProperty.Changed.AddClassHandler<SceneRenderer>((r, _) => { r._points.Clear(); r.Evaluate(); });
        LiveProperty.Changed.AddClassHandler<SceneRenderer>((r, _) => r.Evaluate());
    }

    public SceneData? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }
    public bool Live { get => GetValue(LiveProperty); set => SetValue(LiveProperty, value); }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        WallpaperService.Instance.PropertyChanged += OnServiceChanged;
        ThemeService.Instance.PropertyChanged += OnServiceChanged;
        Evaluate();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        WallpaperService.Instance.PropertyChanged -= OnServiceChanged;
        ThemeService.Instance.PropertyChanged -= OnServiceChanged;
        SetClock(false);
    }

    private void OnServiceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is WallpaperService) Evaluate();
        InvalidateVisual();   // an accent change recolours the scene
    }

    private void Evaluate()
    {
        var w = WallpaperService.Instance;
        var wants = Live && Data is { } d && ((d.HasMotion && w.MotionAllowed) || (d.IsReactive && w.ReactiveAllowed));
        SetClock(wants && VisualRoot != null);
        InvalidateVisual();
    }

    private bool IsAttachedToVisualTree() => VisualRoot != null;

    private void SetClock(bool on)
    {
        if (on == _clockOn) return;
        _clockOn = on;
        if (on) { SceneClock.Acquire(); SceneClock.Ticked += OnTick; }
        else { SceneClock.Ticked -= OnTick; SceneClock.Release(); }
    }

    private void OnTick()
    {
        if (TopLevel.GetTopLevel(this) is Window { WindowState: WindowState.Minimized }) return;
        InvalidateVisual();
    }

    private Color Accent(string key, Color fallback) =>
        Application.Current is { } app && app.TryGetResource(key, app.ActualThemeVariant, out var v) && v is Color c ? c : fallback;

    public override void Render(DrawingContext context)
    {
        if (Data is not { } scene || Bounds.Width < 2 || Bounds.Height < 2) return;
        var size = Bounds.Size;
        var w = WallpaperService.Instance;
        var accent = Accent("ColorAccent", Colors.Gray);
        var accent2 = Accent("ColorAccent2", accent);
        var moving = _clockOn && w.MotionAllowed;
        var reacting = _clockOn && w.ReactiveAllowed;
        var seconds = moving ? SceneClock.Seconds : 0;
        var level = reacting ? w.Level : 0.5;
        var big = Math.Max(size.Width, size.Height);

        if (scene.Background.Length > 0)
            context.FillRectangle(new SolidColorBrush(SceneData.Resolve(scene.Background, accent, accent2)), new Rect(size));

        foreach (var layer in scene.Layers)
        {
            if (layer.Full && w.MinimalTier) continue;
            var opacity = Math.Clamp(layer.Opacity * (1 + layer.Reactive * (level - 0.5) * 2), 0, 1);
            var color = SceneData.WithOpacity(SceneData.Resolve(layer.Color, accent, accent2), opacity);
            var clear = Color.FromArgb(0, color.R, color.G, color.B);
            var drift = moving ? layer.Drift : 0;

            switch (layer.Type)
            {
                case "gradient":
                {
                    var end = layer.Color2.Length > 0 ? SceneData.WithOpacity(SceneData.Resolve(layer.Color2, accent, accent2), opacity) : clear;
                    var a = layer.Angle * Math.PI / 180;
                    var (dx, dy) = (Math.Sin(a) / 2, Math.Cos(a) / 2);
                    context.FillRectangle(new LinearGradientBrush
                    {
                        StartPoint = new RelativePoint(0.5 - dx, 0.5 - dy, RelativeUnit.Relative),
                        EndPoint = new RelativePoint(0.5 + dx, 0.5 + dy, RelativeUnit.Relative),
                        GradientStops = { new GradientStop(color, 0), new GradientStop(end, 1) }
                    }, new Rect(size));
                    break;
                }
                case "radial":
                {
                    var (wx, wy) = SceneData.Wander(seconds, 0.3, drift);
                    var centre = new RelativePoint(layer.X + wx, layer.Y + wy, RelativeUnit.Relative);
                    context.FillRectangle(new RadialGradientBrush
                    {
                        Center = centre, GradientOrigin = centre,
                        RadiusX = new RelativeScalar(layer.Size * big / size.Width, RelativeUnit.Relative),
                        RadiusY = new RelativeScalar(layer.Size * big / size.Height, RelativeUnit.Relative),
                        GradientStops = { new GradientStop(color, 0), new GradientStop(clear, 1) }
                    }, new Rect(size));
                    break;
                }
                case "blobs":
                {
                    var brush = new RadialGradientBrush { GradientStops = { new GradientStop(color, 0), new GradientStop(clear, 1) } };
                    foreach (var (x, y, phase) in PointsOf(layer))
                    {
                        var (wx, wy) = SceneData.Wander(seconds, phase, drift);
                        var r = layer.Size * big * (0.6 + 0.8 * phase);
                        context.DrawEllipse(brush, null, new Point((x + wx) * size.Width, (y + wy) * size.Height), r, r);
                    }
                    break;
                }
                case "stars":
                {
                    var brush = new SolidColorBrush(color);
                    foreach (var (x, y, phase) in PointsOf(layer))
                    {
                        var (wx, wy) = SceneData.Wander(seconds, phase, drift);
                        var r = layer.Size / 2 * (0.5 + phase);
                        context.DrawEllipse(brush, null, new Point((x + wx) * size.Width, (y + wy) * size.Height), r, r);
                    }
                    break;
                }
            }
        }
    }
}
