using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Controls.Shapes;
using NullWave.ViewModels;

namespace NullWave.Views.Controls;

public partial class AppearanceWallpaperView : UserControl
{
    // Below this the options column beside the 260 px preview gets too narrow to read, so the two stack.
    private const double StackBelow = 560;

    public AppearanceWallpaperView()
    {
        InitializeComponent();
        var grid = this.FindControl<Grid>("CardGrid")!;
        var divider = this.FindControl<Border>("CardDivider")!;
        var options = this.FindControl<StackPanel>("CardOptions")!;
        grid.SizeChanged += (_, e) =>
        {
            var stacked = e.NewSize.Width < StackBelow;
            if (stacked == (grid.ColumnDefinitions.Count == 1)) return;
            grid.ColumnDefinitions = new ColumnDefinitions(stacked ? "*" : "260,24,*");
            divider.IsVisible = !stacked;
            Grid.SetColumn(options, stacked ? 0 : 2);
            Grid.SetRow(options, stacked ? 2 : 0);
        };
        WireFocalPicker();
        SettingsViewModel? shown = null;
        AttachedToVisualTree += (_, _) => shown = DataContext as SettingsViewModel;
        DetachedFromVisualTree += (_, _) => shown?.WallpaperStore?.Close(); // no download goes on without its page
    }

    private void WireFocalPicker()
    {
        var layer = this.FindControl<Canvas>("FocalLayer")!;
        var dot = this.FindControl<Ellipse>("FocalDot")!;
        var dragging = false;

        void Place()
        {
            if (DataContext is not SettingsViewModel vm || layer.Bounds.Width <= 0) return;
            Canvas.SetLeft(dot, vm.WallpaperFocalX * layer.Bounds.Width - dot.Width / 2);
            Canvas.SetTop(dot, vm.WallpaperFocalY * layer.Bounds.Height - dot.Height / 2);
        }

        void Pick(PointerEventArgs e)
        {
            if (DataContext is not SettingsViewModel vm || layer.Bounds.Width <= 0 || layer.Bounds.Height <= 0) return;
            var p = e.GetPosition(layer);
            vm.SetWallpaperFocal(p.X / layer.Bounds.Width, p.Y / layer.Bounds.Height);
            Place();
        }

        layer.PointerPressed += (_, e) => { dragging = true; e.Pointer.Capture(layer); Pick(e); e.Handled = true; };
        layer.PointerMoved += (_, e) => { if (dragging) Pick(e); };
        layer.PointerReleased += (_, e) => { dragging = false; e.Pointer.Capture(null); };
        layer.PointerCaptureLost += (_, _) => dragging = false;
        layer.SizeChanged += (_, _) => Place();
        layer.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) Place(); };
        SettingsViewModel? watched = null;
        void OnVmChanged(object? s, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(SettingsViewModel.WallpaperFocalX) or nameof(SettingsViewModel.WallpaperFocalY)) Place();   // Centre button, reset, import
        }
        void Watch(SettingsViewModel? vm)
        {
            if (watched != null) watched.PropertyChanged -= OnVmChanged;
            watched = vm;
            if (watched != null) watched.PropertyChanged += OnVmChanged;
            Place();
        }
        // Only while shown: the settings live as long as the app and would keep the whole closed window.
        AttachedToVisualTree += (_, _) => Watch(DataContext as SettingsViewModel);
        DetachedFromVisualTree += (_, _) => Watch(null);
        DataContextChanged += (_, _) => { if (TopLevel.GetTopLevel(this) != null) Watch(DataContext as SettingsViewModel); };
    }
}
