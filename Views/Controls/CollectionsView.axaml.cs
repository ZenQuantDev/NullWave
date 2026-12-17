using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace NullWave.Views.Controls;

public partial class CollectionsView : DockPanel
{
    public CollectionsView() => AvaloniaXamlLoader.Load(this);
}
