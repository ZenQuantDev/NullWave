using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace NullWave.Helpers;

public static class TextInputFocus
{
    /// <summary>True when a key event came from inside a text field, so list shortcuts like Delete must not fire.</summary>
    public static bool IsWithin(object? source) =>
        source is Visual v && v.GetSelfAndVisualAncestors().Any(a => a is TextBox or AutoCompleteBox);
}
