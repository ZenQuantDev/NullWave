using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;

namespace NullWave.Helpers.Localization;

/// <summary>A closed ComboBox shows a copy of the chosen item's text, made when it was chosen. This copies it again when the text changes, so it follows the language.</summary>
internal static class ChosenText
{
    /// <summary>Once, when the app starts.</summary>
    public static void Register() => ContentControl.ContentProperty.Changed.AddClassHandler<ComboBoxItem>((item, e) =>
    {
        if (item.Parent is ComboBox box && ReferenceEquals(box.SelectedItem, item)) Show(box, e.NewValue);
    });

    // Avalonia opens this to subclasses only, but all our boxes are plain ComboBoxes. If a new Avalonia renames it, the test
    // SettingsViewBindingTests.A_closed_choice_box_follows_the_language fails.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_SelectionBoxItem")]
    private static extern void Show(ComboBox box, object? item);
}