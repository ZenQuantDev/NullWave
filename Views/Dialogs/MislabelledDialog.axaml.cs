using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using NullWave.ViewModels;

namespace NullWave.Views;

public partial class MislabelledDialog : Window
{
    public MislabelledDialog() => AvaloniaXamlLoader.Load(this);

    public MislabelledDialog(IReadOnlyList<MislabelledGroupViewModel> groups) : this() =>
        this.FindControl<ItemsControl>("Groups")!.ItemsSource = groups;

    private void OnApply(object? sender, RoutedEventArgs e) => Close(true);
    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
