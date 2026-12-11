using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.LogicalTree;

namespace NullWave.Helpers;

/// <summary>Icon-only buttons say nothing to a screen reader: their tooltip is used as the name.</summary>
internal static class AccessibleNames
{
    public static void Register()
    {
        // Loaded for the first name (the icon is in place by then), tooltip changes for a new language.
        Control.LoadedEvent.AddClassHandler<Button>((button, _) => Apply(button));
        ToolTip.TipProperty.Changed.AddClassHandler<Button>((button, _) => { if (button.IsLoaded) Apply(button); });
    }

    // Style priority: a name written on the control itself wins. A button with text keeps its text.
    private static void Apply(Button button)
    {
        var hasText = button.Content is string or TextBlock
            || button.Content is Panel panel && panel.GetLogicalDescendants().OfType<TextBlock>().Any();
        if (!hasText && ToolTip.GetTip(button) is string tip)
            button.SetValue(AutomationProperties.NameProperty, tip, BindingPriority.Style);
    }
}
