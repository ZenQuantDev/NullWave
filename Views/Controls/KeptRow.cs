using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace NullWave.Views.Controls;

/// <summary>A list whose rows keep their controls while scrolling (<see cref="KeptRow"/>). The controls belong to the list and not to the row:
/// a row that leaves the screen leaves the tree, and Avalonia would apply all styles again to everything in it when it comes back.</summary>
public sealed class KeptList : ListBox
{
    public KeptList() => Classes.Add("keep-rows"); // its row template, in ControlStyles.axaml

    protected override Type StyleKeyOverride => typeof(ListBox);

    internal void Keep(Control row) => LogicalChildren.Add(row);
}

/// <summary>Shows the item of a row of a <see cref="KeptList"/>. A list empties a row that left the screen before the next item gets it,
/// and Avalonia then throws the controls away and builds them again. This one keeps them and only changes their item.
/// Styles in the row cannot look at the ListBoxItem: a selected row has the class "selected".</summary>
public sealed class KeptRow : Control
{
    public static readonly StyledProperty<object?> ItemProperty = AvaloniaProperty.Register<KeptRow, object?>(nameof(Item));
    public static readonly StyledProperty<IDataTemplate?> RowTemplateProperty = AvaloniaProperty.Register<KeptRow, IDataTemplate?>(nameof(RowTemplate));
    public static readonly StyledProperty<bool> IsSelectedProperty = AvaloniaProperty.Register<KeptRow, bool>(nameof(IsSelected));
    public static readonly StyledProperty<Thickness> PaddingProperty = Decorator.PaddingProperty.AddOwner<KeptRow>();
    private Control? _row;

    public object? Item { get => GetValue(ItemProperty); set => SetValue(ItemProperty, value); }
    /// <summary>The list's ItemTemplate. shortcut: used once, so a list may not change its template later.</summary>
    public IDataTemplate? RowTemplate { get => GetValue(RowTemplateProperty); set => SetValue(RowTemplateProperty, value); }
    public bool IsSelected { get => GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }
    public Thickness Padding { get => GetValue(PaddingProperty); set => SetValue(PaddingProperty, value); }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Show();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsSelectedProperty) _row?.Classes.Set("selected", IsSelected);
        else if (change.Property == ItemProperty || change.Property == RowTemplateProperty) Show();
    }

    private void Show()
    {
        if (Item is not { } item) return; // between two items
        if (_row == null)
        {
            if (this.FindAncestorOfType<KeptList>() is not { } list || RowTemplate?.Build(item) is not { } row) return;
            row.DataContext = item;
            row.Classes.Set("selected", IsSelected);
            list.Keep(_row = row);
            VisualChildren.Add(row);
            InvalidateMeasure();
        }
        else _row.DataContext = item;
    }

    protected override Size MeasureOverride(Size availableSize) => LayoutHelper.MeasureChild(_row, availableSize, Padding);
    protected override Size ArrangeOverride(Size finalSize) => LayoutHelper.ArrangeChild(_row, finalSize, Padding);
}
