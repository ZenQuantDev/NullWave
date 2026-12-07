using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NullWave.ViewModels;

namespace NullWave.Views.Controls;

/// <summary>"This plugin is switched off" line with a way to the Plugins page.</summary>
public partial class PluginOffHint : UserControl
{
    public PluginOffHint() => InitializeComponent();

    private void OnOpenPlugins(object? sender, RoutedEventArgs e) =>
        this.GetVisualAncestors().OfType<Control>().Select(c => c.DataContext).OfType<SettingsViewModel>()
            .FirstOrDefault()?.NavigateSettingsCommand.Execute("Integrations");
}
