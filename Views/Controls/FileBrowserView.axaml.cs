using System;
using System.Linq;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using NullWave.Models.FileSystem;
using Serilog;

namespace NullWave.Views.Controls;

public partial class FileBrowserView : UserControl
{
    public FileBrowserView() => InitializeComponent();
    private bool _suppressNextListingFade;

    protected override async void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (DataContext is not FileBrowserViewModel vm) return;
        vm.PropertyChanged += OnVmPropertyChanged;
        vm.ClearSelectionRequested += OnClearSelectionRequested;
        _suppressNextListingFade = true; // entrance is owned by PageHost's crossfade, not the listing self-fade
        try { await vm.EnsureInitializedAsync(); vm.StartDriveWatch(); }
        catch (Exception ex) { Log.Error(ex, "[FileBrowser] Initialization failed"); }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is FileBrowserViewModel vm)
        {
            vm.PropertyChanged -= OnVmPropertyChanged;
            vm.ClearSelectionRequested -= OnClearSelectionRequested;
            vm.StopDriveWatch();
        }
        base.OnDetachedFromVisualTree(e);
    }

    private void OnClearSelectionRequested() => FileList.UnselectAll();

    private void OnListSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox lb && DataContext is FileBrowserViewModel vm)
        {
            var selected = lb.SelectedItems?.OfType<FileSystemNode>() ?? Enumerable.Empty<FileSystemNode>();
            vm.UpdateSelection(selected);
        }
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DataContext is not FileBrowserViewModel vm) return;

        if (e.PropertyName == nameof(FileBrowserViewModel.CurrentNodes))
        {
            if (_suppressNextListingFade) { _suppressNextListingFade = false; return; } // skip the first (entrance) population; PageHost fades the whole view
            if (EffectsTierResolver.Shared.Current == EffectsTier.Minimal) return;
            var t = ListingArea.Transitions;
            ListingArea.Transitions = null;
            ListingArea.Opacity = 0;
            Dispatcher.UIThread.Post(() => { ListingArea.Transitions = t; ListingArea.Opacity = 1; }, DispatcherPriority.Render);
        }
        else if (e.PropertyName == nameof(FileBrowserViewModel.IsEditingPath) && vm.IsEditingPath)
        {
            Dispatcher.UIThread.Post(() => { PathBox.Focus(); PathBox.SelectAll(); }, DispatcherPriority.Input);
        }
        else if (e.PropertyName == nameof(FileBrowserViewModel.CurrentPath))
        {
            Dispatcher.UIThread.Post(() =>
            {
                BreadcrumbScroll.ScrollToEnd();
                BringActivePlaceIntoView();
            }, DispatcherPriority.Background);
        }
    }

    private void BringActivePlaceIntoView()
    {
        if (DataContext is not FileBrowserViewModel vm) return;
        for (int i = 0; i < vm.Places.Count; i++)
        {
            if (!vm.Places[i].IsCurrentPlace) continue;
            if (PlacesList.ContainerFromIndex(i) is Control c) c.BringIntoView();
            return;
        }
    }

    private void OnListDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Visual v && v.FindAncestorOfType<Button>() != null) return;
        if (DataContext is FileBrowserViewModel vm) vm.OpenFileCommand.Execute(vm.SelectedNode);
    }

    // Shared menu look; files get play/queue/import, folders get open, selections get the bulk actions.
    private void OnListContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (DataContext is not FileBrowserViewModel vm) return;
        FileSystemNode? node = null;
        for (var v = e.Source as Visual; v != null && node == null; v = v.GetVisualParent()) node = (v as Control)?.DataContext as FileSystemNode;
        if (node == null) return;
        e.Handled = true;
        var L = LocalizationService.Instance;
        var selected = FileList.SelectedItems?.OfType<FileSystemNode>().Where(n => n.IsAudio).ToList() ?? new();
        var path = node.Path;
        object?[] entries = selected.Count > 1 && selected.Contains(node)
            ? new object?[]
            {
                Menus.AppMenu.Title(string.Format(L["Common_SelectedCount"], selected.Count)),
                Menus.AppMenu.Sep(),
                Menus.AppMenu.Item(L["Files_Bulk_Queue"], Material.Icons.MaterialIconKind.PlaylistPlus, vm.BulkQueueCommand),
                Menus.AppMenu.Item(L["Files_Bulk_Import"], Material.Icons.MaterialIconKind.LibraryPlus, vm.BulkImportCommand),
            }
            : new object?[]
            {
                node.IsAudio ? Menus.AppMenu.Item(L["ContextMenu_Play"], Material.Icons.MaterialIconKind.Play, vm.PlayFileCommand, node) : null,
                node.IsAudio ? Menus.AppMenu.Item(L["ContextMenu_AddToQueue"], Material.Icons.MaterialIconKind.PlaylistPlus, vm.AddToQueueCommand, node) : null,
                node.IsAudio ? Menus.AppMenu.Item(L["ContextMenu_AddToLibrary"], Material.Icons.MaterialIconKind.LibraryPlus, vm.AddToLibraryCommand, node) : null,
                node.IsFolderLike ? Menus.AppMenu.Item(L["ContextMenu_Open"], Material.Icons.MaterialIconKind.FolderOpenOutline, vm.OpenFileCommand, node) : null,
                Menus.AppMenu.Sep(),
                Menus.AppMenu.Action(L["ContextMenu_OpenFileLocation"], Material.Icons.MaterialIconKind.FolderSearchOutline, () => NullWave.Helpers.ShellHelper.RevealInExplorer(path)),
                Menus.AppMenu.Action(L["ContextMenu_CopyFilePath"], Material.Icons.MaterialIconKind.ContentCopy, () => _ = NullWave.Helpers.ClipboardHelper.SetTextAsync(path)),
            };
        Menus.AppMenu.Build(entries).ShowAt(FileList, true);
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not FileBrowserViewModel vm) return;
        switch (e.Key)
        {
            case Key.Enter: vm.OpenFileCommand.Execute(vm.SelectedNode); e.Handled = true; break;
            case Key.F5: vm.RefreshCommand.Execute(null); e.Handled = true; break;
        }
    }

    private void OnPathEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not FileBrowserViewModel vm) return;
        if (e.Key == Key.Enter) { vm.CommitEditPathCommand.Execute(null); e.Handled = true; }
        else if (e.Key == Key.Escape) { vm.CancelEditPathCommand.Execute(null); e.Handled = true; }
    }

    private void OnPathEditorLostFocus(object? s, RoutedEventArgs e)
    {
        if (DataContext is FileBrowserViewModel vm) vm.CancelEditPathCommand.Execute(null);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (DataContext is not FileBrowserViewModel vm) return;
        if (e.Source is TextBox) return;

        bool alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);

        if (e.Key == Key.Back && !ctrl && !alt && vm.CanGoUp)
        {
            vm.GoUpCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (alt && e.Key == Key.Left && vm.CanGoBack) { vm.GoBackCommand.Execute(null); e.Handled = true; }
        else if (alt && e.Key == Key.Right && vm.CanGoForward) { vm.GoForwardCommand.Execute(null); e.Handled = true; }
        else if (alt && e.Key == Key.Up && vm.CanGoUp) { vm.GoUpCommand.Execute(null); e.Handled = true; }
        else if (ctrl && e.Key == Key.L) { vm.StartEditPathCommand.Execute(null); e.Handled = true; }
    }
}