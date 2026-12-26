using Avalonia;
using Avalonia.Controls;

namespace NullWave.Views.Controls;

/// <summary>The yearly recap as a picture of a fixed size: 1080 x 1920, or 1080 x 1350 with the two lists side by side.</summary>
public partial class RecapPicture : UserControl
{
    public static readonly StyledProperty<bool> IsTallProperty = AvaloniaProperty.Register<RecapPicture, bool>(nameof(IsTall), true);
    public bool IsTall { get => GetValue(IsTallProperty); set => SetValue(IsTallProperty, value); }

    public RecapPicture()
    {
        InitializeComponent();
        Place();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsTallProperty) Place();
    }

    private void Place()
    {
        Height = IsTall ? 1920 : 1350;
        CoverBox.Width = CoverBox.Height = IsTall ? 400 : 260;
        Lists.ColumnDefinitions = new(IsTall ? "*" : "5*,4*");
        Lists.RowDefinitions = new(IsTall ? "Auto,Auto" : "Auto");
        Grid.SetRow(Artists, IsTall ? 1 : 0);
        Grid.SetColumn(Artists, IsTall ? 0 : 1);
    }
}
