using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using NullWave.Services;

namespace NullWave.Views.Controls;

/// <summary>
/// The controller buttons for the window it sits in. Shows when a controller connects or is used, fades after
/// <see cref="ShowFor"/>; never takes input.
/// </summary>
public partial class GamepadHintBar : UserControl
{
    internal static readonly TimeSpan ShowFor = TimeSpan.FromSeconds(8);
    private readonly DispatcherTimer _hide = new() { Interval = ShowFor };

    public GamepadHintBar()
    {
        InitializeComponent();
        _hide.Tick += (_, _) => { _hide.Stop(); Opacity = 0; };
    }

    /// <summary>"KEY|label" pairs for a window: the shared buttons plus what Back and the shoulders do there.</summary>
    internal static string[] HintsFor(Window? window)
    {
        string L(string key) => LocalizationService.Instance[key];
        var main = window is MainWindow;
        return
        [
            "✥|" + L("Pad_Move"),
            "A|" + L("Pad_Select"),
            "B|" + L(main ? "Pad_Back" : "Pad_Close"),
            "LB RB|" + L(main ? "Pad_Section" : "Pad_Tab"),
            "X|" + L("Pad_PlayPause"),
            .. main ? new[] { "Y|" + L("Pad_Queue"), "Start|" + L("Pad_Settings") } : [],
        ];
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        GamepadRouter.Used += OnUsed;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        GamepadRouter.Used -= OnUsed;
        _hide.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnUsed()
    {
        if (TopLevel.GetTopLevel(this) is not Window { IsActive: true } window) return;
        Items.ItemsSource = HintsFor(window); // rebuilt each time, so a language change shows up
        Opacity = 1;
        _hide.Stop();
        _hide.Start();
    }

    private void OnItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is not StackPanel { DataContext: string hint } panel || panel.Children.Count > 0) return;
        var parts = hint.Split('|', 2);
        foreach (var key in parts[0].Split(' '))
            panel.Children.Add(new Border { Classes = { "pad-key" }, Child = new TextBlock { Text = key } });
        panel.Children.Add(new TextBlock { Text = parts[1], Classes = { "setting-note" }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
    }
}
