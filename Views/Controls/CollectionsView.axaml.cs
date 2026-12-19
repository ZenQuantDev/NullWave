using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using NullWave.ViewModels;

namespace NullWave.Views.Controls;

/// <summary>One line of cards in the Albums/Artists grid.</summary>
public sealed record CollectionRow(IReadOnlyList<CollectionCard> Cards);

public partial class CollectionsView : DockPanel
{
    private const double CardSlot = 188;   // card width 176 + 2 x 6 margin
    private ItemsControl _rows = null!;
    private System.Collections.ObjectModel.ObservableCollection<CollectionCard>? _source;
    private int _columns = 1;

    public CollectionsView()
    {
        AvaloniaXamlLoader.Load(this);
        _rows = this.FindControl<ItemsControl>("CardRows")!;
        DataContextChanged += (_, _) => Watch();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != BoundsProperty) return;
        var columns = Math.Max(1, (int)((Bounds.Width - 16) / CardSlot));
        if (columns != _columns) { _columns = columns; Rebuild(); }
    }

    // Cards are laid out in rows so the list can be virtual: building every card at once froze the window
    // each time the page opened, and the page fade never showed.
    private void Watch()
    {
        if (_source != null) _source.CollectionChanged -= OnCardsChanged;
        _source = (DataContext as CollectionsViewModel)?.Cards;
        if (_source != null) _source.CollectionChanged += OnCardsChanged;
        Rebuild();
    }

    private void OnCardsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Rebuild();

    private void Rebuild()
    {
        if (Bounds.Width <= 0) return;   // not laid out yet: the first size change builds the rows once, with the right column count
        _rows.ItemsSource = _source?.Chunk(_columns).Select(c => new CollectionRow(c)).ToList();
    }
}
