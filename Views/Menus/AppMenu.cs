using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Layout;
using Material.Icons;
using Material.Icons.Avalonia;

namespace NullWave.Views.Menus;

/// <summary>
/// Builds every right-click menu in NullWave, so they all look and behave the same (styles live in
/// Themes/ControlStyles.axaml under CONTEXT MENUS). Callers list entries; null entries are skipped and
/// stray separators collapse, so conditional items stay one-liners.
/// </summary>
public static class AppMenu
{
    /// <summary>Builds a context menu from the entries; nulls are dropped and stray or doubled separators are tidied.</summary>
    public static MenuFlyout Build(IEnumerable<object?> entries)
    {
        var menu = new MenuFlyout();
        foreach (var entry in Tidy(entries)) menu.Items.Add(entry);
        return menu;
    }

    /// <summary>Drops nulls, leading/trailing separators and separators next to each other.</summary>
    internal static List<object> Tidy(IEnumerable<object?> entries)
    {
        var result = new List<object>();
        foreach (var entry in entries)
        {
            if (entry == null) continue;
            if (entry is Separator && (result.Count == 0 || result[^1] is Separator)) continue;
            result.Add(entry);
        }
        while (result.Count > 0 && result[^1] is Separator) result.RemoveAt(result.Count - 1);
        return result;
    }

    public static Separator Sep() => new();

    /// <summary>A menu item with an icon, an optional command, parameter and shortcut text.</summary>
    public static MenuItem Item(string header, MaterialIconKind icon, ICommand? command = null, object? parameter = null, string? shortcut = null)
        => new()
        {
            Header = HeaderContent(header, shortcut),
            Icon = new MaterialIcon { Kind = icon, Width = 16, Height = 16 },
            Command = command,
            CommandParameter = parameter,
        };

    /// <summary>A menu item that runs a callback when clicked.</summary>
    public static MenuItem Action(string header, MaterialIconKind icon, Action onClick, string? shortcut = null)
    {
        var item = Item(header, icon, shortcut: shortcut);
        item.Click += (_, _) => onClick();
        return item;
    }

    /// <summary>A red "delete" style item bound to a command (trash icon).</summary>
    public static MenuItem Danger(string header, ICommand command, object? parameter = null, string? shortcut = null)
    {
        var item = Item(header, MaterialIconKind.TrashCanOutline, command, parameter, shortcut);
        item.Classes.Add("danger");
        return item;
    }

    /// <summary>A red item that runs a callback.</summary>
    public static MenuItem DangerAction(string header, MaterialIconKind icon, Action onClick)
    {
        var item = Action(header, icon, onClick);
        item.Classes.Add("danger");
        return item;
    }

    /// <summary>A caption row such as "3 selected"; not clickable.</summary>
    public static MenuItem Title(string text)
    {
        var item = new MenuItem { Header = text, IsEnabled = false };
        item.Classes.Add("menu-title");
        return item;
    }

    /// <summary>An item that opens a sub-menu of the given children.</summary>
    public static MenuItem Sub(string header, MaterialIconKind icon, IEnumerable<object?> children)
    {
        var item = Item(header, icon);
        foreach (var child in Tidy(children)) item.Items.Add(child);
        return item;
    }

    // The template's own gesture column clipped in flyouts ("Delet"), so the shortcut is part of the header.
    private static object HeaderContent(string header, string? shortcut)
    {
        if (string.IsNullOrEmpty(shortcut)) return header;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), HorizontalAlignment = HorizontalAlignment.Stretch };
        grid.Children.Add(new TextBlock { Text = header, VerticalAlignment = VerticalAlignment.Center });
        var key = new TextBlock { Text = shortcut };
        key.Classes.Add("menu-shortcut");
        Grid.SetColumn(key, 1);
        grid.Children.Add(key);
        return grid;
    }
}
