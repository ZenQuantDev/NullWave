using System;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.LogicalTree;

namespace NullWave.Helpers;

/// <summary>
/// Gives a screen reader a name for controls that have none of their own: an icon button its tooltip, a button with a
/// panel its text, a setting its title, a text box its placeholder. Labels are linked, not copied, so they follow
/// language changes and recycled list rows. A name written on the control itself wins.
/// </summary>
internal static class AccessibleNames
{
    /// <summary>Hooks control loading so buttons, switches, combo boxes, text boxes and sliders get an accessible name (from their tooltip or label) for screen readers.</summary>
    public static void Register()
    {
        // Loaded for the first name (the content is in place by then), tooltip changes for a new language.
        Control.LoadedEvent.AddClassHandler<Button>((button, _) => Apply(button));
        ToolTip.TipProperty.Changed.AddClassHandler<Button>((button, _) => { if (button.IsLoaded) Apply(button); });
        Control.LoadedEvent.AddClassHandler<ToggleSwitch>((c, _) => Label(c));
        Control.LoadedEvent.AddClassHandler<ComboBox>((c, _) => Label(c));
        Control.LoadedEvent.AddClassHandler<TextBox>((c, _) => Label(c));
        Control.LoadedEvent.AddClassHandler<RangeBase>((c, _) => { if (c is not (ScrollBar or ProgressBar)) Label(c); });
    }

    private static void Apply(Button button)
    {
        if (button.Content is string or TextBlock) return;
        var text = (button.Content as Panel)?.GetLogicalDescendants().OfType<TextBlock>().ToList();
        if (text is { Count: > 0 })
            Link(button, text.FirstOrDefault(t => t.IsVisible && !string.IsNullOrWhiteSpace(t.Text)) ?? text[0]);
        else if (ToolTip.GetTip(button) is string tip)
            Put(button, AutomationProperties.NameProperty, tip);
    }

    private static void Label(Control control)
    {
        if (control.TemplatedParent != null || control.IsSet(AutomationProperties.NameProperty)
            || control.IsSet(AutomationProperties.LabeledByProperty)) return;

        if (control is TextBox box && !string.IsNullOrWhiteSpace(box.PlaceholderText))
        {
            box.Bind(AutomationProperties.NameProperty, box.GetObservable(TextBox.PlaceholderTextProperty), BindingPriority.Style);
            return;
        }

        // The title of the settings card around it. Two titles in the same box would be a guess, so then none.
        var parent = control.GetLogicalParent();
        for (var level = 0; parent != null && level < 4; level++, parent = parent.GetLogicalParent())
        {
            var titles = parent.GetLogicalDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("setting-title")).Take(2).ToList();
            if (titles.Count == 1) Link(control, titles[0]);
            if (titles.Count > 0) return;
        }
    }

    private static void Link(Control control, TextBlock label) => Put(control, AutomationProperties.LabeledByProperty, label);

    // The name this class gave a control. Disposing it takes the name away again.
    private static readonly AttachedProperty<IDisposable?> OwnProperty =
        AvaloniaProperty.RegisterAttached<Control, IDisposable?>("Own", typeof(AccessibleNames));

    /// <summary>A value set as a style is kept next to the earlier ones, so the earlier one goes first: a button is loaded again with every page change.</summary>
    private static void Put<T>(Control control, StyledProperty<T> property, T value)
    {
        if (Equals(control.GetValue(property), value)) return;
        control.GetValue(OwnProperty)?.Dispose();
        control.SetValue(OwnProperty, control.SetValue(property, value, BindingPriority.Style));
    }
}
