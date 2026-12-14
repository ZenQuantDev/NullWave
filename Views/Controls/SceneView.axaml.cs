using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using NullWave.Services;

namespace NullWave.Views.Controls;

/// <summary>Draws one procedural wallpaper scene by id (see WallpaperScenes). Only the shown scene sits in the visual tree:
/// the others are built but kept out of it, so they cost no layout, bindings or drawing (the gallery shows many tiles).</summary>
public partial class SceneView : UserControl
{
    public static readonly StyledProperty<string?> SceneIdProperty = AvaloniaProperty.Register<SceneView, string?>(nameof(SceneId));

    private readonly Panel _host;
    private readonly Dictionary<string, Control> _scenes = new();

    public SceneView()
    {
        InitializeComponent();
        _host = (Panel)Content!;
        foreach (var child in _host.Children.ToArray())
            if (child.Tag is string id) { _scenes[id] = child; _host.Children.Remove(child); }
        Show(SceneId);
    }

    static SceneView()
    {
        SceneIdProperty.Changed.AddClassHandler<SceneView>((v, e) => v.Show(e.NewValue as string));
        LiveProperty.Changed.AddClassHandler<SceneView>((v, _) => v.Show(v.SceneId));
    }

    public string? SceneId { get => GetValue(SceneIdProperty); set => SetValue(SceneIdProperty, value); }

    public static readonly StyledProperty<bool> LiveProperty = AvaloniaProperty.Register<SceneView, bool>(nameof(Live));

    /// <summary>True for the real background (data scenes may move and react to music); gallery tiles stay still.</summary>
    public bool Live { get => GetValue(LiveProperty); set => SetValue(LiveProperty, value); }

    private void Show(string? id)
    {
        _host.Children.Clear();
        if (id != null && _scenes.TryGetValue(id, out var scene)) _host.Children.Add(scene);
        else if (DataScenes.Get(id) is { } data) _host.Children.Add(new SceneRenderer { Data = data, Live = Live });
    }
}
