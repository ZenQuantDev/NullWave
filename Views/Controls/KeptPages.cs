using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace NullWave.Views.Controls;

/// <summary>Changes between pages that are kept, with the page transition. A shown page stays in the logical tree when another one takes its place:
/// Avalonia applies every style in a page again when it comes back into that tree, which was most of the time a change took.</summary>
public sealed class KeptPages : TransitioningContentControl
{
    private readonly Dictionary<Control, Slot> _slots = [];

    protected override Type StyleKeyOverride => typeof(TransitioningContentControl);

    public void Show(Control page)
    {
        if (!_slots.TryGetValue(page, out var slot))
        {
            _slots[page] = slot = new Slot(page);
            LogicalChildren.Add(page);
        }
        Content = slot;
    }

    // Goes in and out of the tree in place of its page.
    private sealed class Slot : Control
    {
        public Slot(Control page) => VisualChildren.Add(page);

        // Avalonia ends an endless animation when its control leaves the screen, and only styles that are applied anew start it again.
        protected override void OnLoaded(RoutedEventArgs e)
        {
            base.OnLoaded(e);
            foreach (var bar in this.GetVisualDescendants().OfType<ProgressBar>().Where(b => b.IsIndeterminate).ToList())
            {
                bar.SetCurrentValue(ProgressBar.IsIndeterminateProperty, false); // keeps a binding
                bar.SetCurrentValue(ProgressBar.IsIndeterminateProperty, true);
            }
        }
    }
}
