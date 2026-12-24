using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using NullWave.Services;
using NullWave.ViewModels.Settings;

namespace NullWave.Views;

/// <summary>Offers NullWave's own plugins from the store. Closes with true for "Install"; the rows hold what was ticked.</summary>
public partial class StarterPluginsDialog : Window
{
    public StarterPluginsDialog() => InitializeComponent();

    public StarterPluginsDialog(IReadOnlyList<StarterRowViewModel> rows, bool afterSetup) : this()
    {
        Heading.Text = LocalizationService.Instance[afterSetup ? "Starter_Heading_New" : "Starter_Heading_Moved"];
        Rows.ItemsSource = rows;
        foreach (var row in rows)
            row.PropertyChanged += (_, _) => InstallButton.IsEnabled = rows.Any(r => r.IsChosen);
    }

    private void OnInstall(object? sender, RoutedEventArgs e) => Close(true);
    private void OnNotNow(object? sender, RoutedEventArgs e) => Close(false);
}
