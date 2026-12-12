using Avalonia.Controls;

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
    }
}
