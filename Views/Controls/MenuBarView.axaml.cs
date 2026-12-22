using System;
using Avalonia.Controls;

namespace NullWave.Views.Controls;

public partial class MenuBarView : Menu
{
    // Without this it finds no theme of its own and draws nothing (0 px high).
    protected override Type StyleKeyOverride => typeof(Menu);

    public MenuBarView()
    {
        InitializeComponent();
    }
}
