using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using NullWave.Helpers;
using NullWave.Helpers.Diagnostics;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Serilog;

namespace NullWave.Views.Windows;

public partial class ProfileWindow : Window
{
    public ProfileWindow()
    {
        InitializeComponent();
        WallpaperChromeSync.Attach(this);
        Loaded += OnWindowLoaded;
        Closed += (_, _) => (DataContext as UserProfileViewModel)?.Recap?.CloseCommand.Execute(null); // the next profile window starts with the profile
    }

    private async void OnWindowLoaded(object? sender, RoutedEventArgs e)
    {
        Loaded -= OnWindowLoaded;
        if (DataContext is not UserProfileViewModel vm) return;
        vm.EnsureShareAssets();
        vm.ShowArtistPhotos();
        if (!vm.OfferCopiedText) return;

        try
        {
            var text = await ClipboardHelper.GetTextAsync();
            if (string.IsNullOrWhiteSpace(text)) return;
            
            if (ShareLink.TryParseTrack(text, out _, out _)) return;

            if (!ShareLink.TryParseProfile(text, out var encoded)) return;
            var payload = ProfileShareService.Decode(encoded);
            if (payload == null) return;

            if (string.Equals(payload.Code, vm.ShareCode, StringComparison.OrdinalIgnoreCase)) return;

            var loc = LocalizationService.Instance;
            ToastService.Instance.Show(string.Format(loc["Toast_Profile_FoundInClipboard"], payload.Name), ToastType.Info, durationMs: 10000,
                actionText: loc["Toast_Profile_Compare"], actionCallback: () => vm.ImportShareString(encoded), scope: "clipboard-profile");
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "[ProfileWindow] Clipboard share detection skipped");
        }
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is UserProfileViewModel { Recap: { IsOpen: true } recap } && e.Key is Key.Escape or Key.E)
        {
            if (e.Key == Key.Escape) recap.CloseCommand.Execute(null); // Ctrl+E would save the profile card behind it
            e.Handled = true;
        }
        else if (e.Key == Key.E && e.KeyModifiers == KeyModifiers.Control)
        {
            ExportProfileCard(ProfileCard, "Picker_ExportProfileCard", "NullWave");
            e.Handled = true;
        }
        else if (e.Key == Key.F3)
        {
            PerfOverlayController.Toggle();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (DataContext is UserProfileViewModel vm && vm.IsEditorOpen)
                vm.IsEditorOpen = false;
            else
                Close();
        }
    }

    private void OnExportProfileClicked(object? sender, RoutedEventArgs e) => ExportProfileCard(ProfileCard, "Picker_ExportProfileCard", "NullWave");

    private void OnSavePassClicked(object? sender, RoutedEventArgs e) => ExportProfileCard(PassTile, "Picker_SavePass", "NullWave-pass");


    // Saves a part of the window (the profile card, or the pass) as a JPEG or PNG the user picks.
    private async void ExportProfileCard(Control target, string titleKey, string suffix)
    {
        if (DataContext is not UserProfileViewModel vm) return;
        vm.EnsureShareAssets();
        vm.ShowArtistPhotos();
        CardMenuButton.IsVisible = false; // a button makes no sense in a picture (its opacity is animated, so that would come too late)
        try
        {
            if (await ControlPicture.SaveWithPicker(this, target, titleKey, $"{FileNamer.ReplaceInvalid(vm.Username)}_{suffix}")) vm.TriggerExportSuccessToast();
        }
        finally { CardMenuButton.IsVisible = true; }
    }

    private void OnImportShareClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not UserProfileViewModel vm) return;
        var raw = ImportShareBox.Text;
        if (string.IsNullOrWhiteSpace(raw))
        {
            ToastService.Instance.Show(LocalizationService.Instance["Toast_Profile_PasteFirst"], ToastType.Warning);
            return;
        }

        // An invite from another device pairs it; the result shows in the Devices card above.
        if (NullWave.Services.P2P.PairingInvite.LooksLikeInvite(raw))
        {
            if (vm.Devices is not { } devices) return;
            devices.JoinText = raw;
            devices.JoinCommand.Execute(null);
            ImportShareBox.Text = string.Empty;
            return;
        }

        if (ShareLink.TryParseTrack(raw, out _, out _))
        {
            ToastService.Instance.Show(
                LocalizationService.Instance["Toast_TrackLink_Unsupported"],
                type: ToastType.Info,
                durationMs: 6000,
                title: LocalizationService.Instance["Toast_TrackLink_Title"]);
            return;
        }

        vm.ImportShareString(raw);
    }

    private async void OnBadgeDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not UserProfileViewModel vm) return;
        e.Handled = true;
        var files = e.DataTransfer.TryGetFiles();
        if (files == null) return;

        foreach (var item in files)
        {
            if (item is IStorageFile file && file.Name.EndsWith(".nwbadge", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    await using var stream = await file.OpenReadAsync();
                    using var reader = new StreamReader(stream);
                    var json = await reader.ReadToEndAsync();
                    vm.ImportBadge(json);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to read dropped badge file.");
                }
            }
        }
    }
}