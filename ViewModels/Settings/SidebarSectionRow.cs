using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NullWave.ViewModels;

/// <summary>One line of Settings > Appearance > Sidebar sections: a section's name, its show switch and whether it can move up or down.</summary>
public sealed partial class SidebarSectionRow : ObservableObject
{
    private readonly Action<string, bool> _setVisible;

    public SidebarSectionRow(string id, string label, bool isVisible, bool canMoveUp, bool canMoveDown, Action<string, bool> setVisible)
    {
        Id = id; Label = label; _isVisible = isVisible; CanMoveUp = canMoveUp; CanMoveDown = canMoveDown; _setVisible = setVisible;
    }

    public string Id { get; }
    public string Label { get; }
    public bool CanMoveUp { get; }
    public bool CanMoveDown { get; }

    [ObservableProperty] private bool _isVisible;

    partial void OnIsVisibleChanged(bool value) => _setVisible(Id, value);
}
