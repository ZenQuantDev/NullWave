using Avalonia;
using Avalonia.Controls;

namespace NullWave.Views.Controls;

/// <summary>Draws one procedural wallpaper scene by id (see WallpaperScenes).</summary>
public partial class SceneView : UserControl
{
    public static readonly StyledProperty<string?> SceneIdProperty = AvaloniaProperty.Register<SceneView, string?>(nameof(SceneId));

    public SceneView() => InitializeComponent();

    public string? SceneId { get => GetValue(SceneIdProperty); set => SetValue(SceneIdProperty, value); }
}
