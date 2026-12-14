using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Services;

namespace NullWave.ViewModels.Dialogs;

public sealed partial class KeymapEditRow : ObservableObject
{
    public KeymapEditRow(KeyAction action, string label, string keys, bool canReset)
    {
        Action = action; Label = label; Keys = keys; CanReset = canReset;
    }

    public KeyAction Action { get; }
    public string Label { get; }
    public string Keys { get; }
    public bool CanReset { get; }
    [ObservableProperty] private bool _capturing;
}

/// <summary>Edit shortcuts without touching keymap.json by hand. One new key combination replaces what an action had; every change is written and applied at once.</summary>
public sealed partial class KeymapEditorViewModel : ObservableObject
{
    private readonly string _path;

    public KeymapEditorViewModel(string path)
    {
        _path = path;
        Refresh();
    }

    public ObservableCollection<KeymapEditRow> Rows { get; } = new();
    [ObservableProperty] private string _message = "";

    private KeymapEditRow? Capturing => Rows.FirstOrDefault(r => r.Capturing);
    public bool IsCapturing => Capturing != null;

    private void Refresh()
    {
        var loc = LocalizationService.Instance;
        var km = Keymap.Current;
        Rows.Clear();
        foreach (var action in Keymap.Actions)
        {
            var keys = string.Join("  /  ", km.GesturesFor(action).Select(Keymap.Format));
            Rows.Add(new KeymapEditRow(action, loc["Shortcut_" + action], keys.Length == 0 ? "-" : keys, km.IsOverridden(action)));
        }
    }

    [RelayCommand]
    private void Change(KeymapEditRow row)
    {
        foreach (var r in Rows) r.Capturing = r == row;
        Message = LocalizationService.Instance["Keymap_Press"];
    }

    [RelayCommand]
    private void Reset(KeymapEditRow row) => Save(row.Action, null);

    /// <summary>Feeds a key press to the row that is waiting for one. Returns false when none is, so the window can ignore the key.</summary>
    public bool Capture(Key key, KeyModifiers modifiers)
    {
        if (Capturing is not { } row) return false;
        if (key == Key.Escape) { row.Capturing = false; Message = ""; return true; }
        if (key is Key.None or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
            return true;   // still holding modifiers: wait for the real key

        var gesture = new KeyGesture(key, modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.Meta));
        if (Keymap.FiresInText(row.Action) && Keymap.IsSingleCharacter(gesture.Key, gesture.KeyModifiers))
        {
            Message = LocalizationService.Instance["Keymap_NeedsModifier"];   // it would fire while the user types
            return true;
        }
        if (Keymap.Current.OwnerOf(row.Action, gesture) is { } owner)
        {
            Message = string.Format(LocalizationService.Instance["Keymap_InUse"], Keymap.Format(gesture), LocalizationService.Instance["Shortcut_" + owner]);
            return true;   // stay in capture so another key can be tried
        }
        Save(row.Action, gesture);
        return true;
    }

    private void Save(KeyAction action, KeyGesture? gesture)
    {
        if (Keymap.SetOverride(_path, action, gesture))
        {
            Keymap.Reload(_path);
            Message = "";
        }
        else Message = LocalizationService.Instance["Keymap_SaveFailed"];
        Refresh();
    }
}
