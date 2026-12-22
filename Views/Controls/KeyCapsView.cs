using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System.Text.RegularExpressions;

namespace NullWave.Views.Controls;

/// <summary>Shows a shortcut text such as "N  /  Ctrl+→ Right" as small key badges: one group per alternative, one badge per key.
/// It wraps when the room is narrow, so it works in a small window as well as a wide one.</summary>
public sealed class KeyCapsView : WrapPanel
{
    public static readonly StyledProperty<string?> KeysProperty = AvaloniaProperty.Register<KeyCapsView, string?>(nameof(Keys));

    static KeyCapsView() => KeysProperty.Changed.AddClassHandler<KeyCapsView>((v, _) => v.Rebuild());

    public string? Keys { get => GetValue(KeysProperty); set => SetValue(KeysProperty, value); }

    /// <summary>"Ctrl+→ Right  /  N" becomes [[Ctrl, →], [N]]. The word after an arrow is dropped; the arrow says it.</summary>
    public static List<List<string>> Parse(string? text)
    {
        var result = new List<List<string>>();
        if (string.IsNullOrWhiteSpace(text) || text.Trim() == "-") return result;
        foreach (var combo in Regex.Split(text.Trim(), @"\s+/\s+"))
        {
            var keys = new List<string>();
            var plusKey = combo.EndsWith('+'); // "Ctrl++": the last plus is the key itself
            foreach (var part in combo.Split('+', StringSplitOptions.TrimEntries))
            {
                if (part.Length == 0) continue;
                keys.Add(part.Length > 2 && part[1] == ' ' && "←→↑↓".Contains(part[0]) ? part[0].ToString() : part);
            }
            if (plusKey) keys.Add("+");
            if (keys.Count > 0) result.Add(keys);
        }
        return result;
    }

    private void Rebuild()
    {
        Children.Clear();
        Orientation = Orientation.Horizontal;
        foreach (var combo in Parse(Keys))
        {
            var group = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, Margin = new Thickness(0, 2, 8, 2) };
            foreach (var key in combo) group.Children.Add(Cap(key));
            Children.Add(group);
        }
    }

    private Border Cap(string key)
    {
        var cap = new Border
        {
            MinWidth = 24, Height = 24, Padding = new Thickness(7, 0),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1, 1, 1, 2),
            Child = new TextBlock { Text = key, FontSize = key.Length == 1 && "←→↑↓".Contains(key[0]) ? 15 : 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center },
        };
        cap.Bind(Border.BackgroundProperty, this.GetResourceObservable("BrushSurface2"));
        cap.Bind(Border.BorderBrushProperty, this.GetResourceObservable("BrushBorder"));
        return cap;
    }
}
