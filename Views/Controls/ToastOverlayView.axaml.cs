using System.Collections.Specialized;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.Views.Controls;

public partial class ToastOverlayView : UserControl
{
    public ToastOverlayView()
    {
        InitializeComponent();
        // Main window, Settings and Profile each hold one; only the ones on screen listen.
        AttachedToVisualTree += (_, _) => ToastService.Instance.ActiveToasts.CollectionChanged += Announce;
        DetachedFromVisualTree += (_, _) => ToastService.Instance.ActiveToasts.CollectionChanged -= Announce;
    }

    // Avalonia raises no event for a new name, so the live region is told by hand.
    // shortcut: a toast that is updated in place is not read again; announce updates if someone misses them.
    private void Announce(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // One announcement, from the window in front.
        if (TopLevel.GetTopLevel(this) is Window { IsActive: false }) return;
        if (e.Action != NotifyCollectionChangedAction.Add || e.NewItems?[0] is not LiveNotification n) return;
        var text = $"{n.Title}. {n.Message}";
        AutomationProperties.SetName(this, text);
        ControlAutomationPeer.CreatePeerForElement(this)
            .RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, null, text);
    }

    private void OnToastPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is Control c && c.DataContext is LiveNotification n)
            ToastService.Instance.PauseAutoDismiss(n);
    }

    private void OnToastPointerExited(object? sender, PointerEventArgs e)
    {
        if (sender is Control c && c.DataContext is LiveNotification n)
            ToastService.Instance.ResumeAutoDismiss(n);
    }
}