using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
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
        if (e.Key == Key.E && e.KeyModifiers == KeyModifiers.Control)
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


    // Renders a part of the window (the profile card, or the pass) to a JPEG or PNG the user picks.
    private async void ExportProfileCard(Control target, string titleKey, string suffix)
    {
        if (DataContext is not UserProfileViewModel vm) return;
        vm.EnsureShareAssets();
        vm.ShowArtistPhotos();
        var topLevel = GetTopLevel(this);
        if (topLevel == null) return;
        var file = await topLevel.StorageProvider.SaveFileAsync(new FilePickerSaveOptions
        {
            Title = LocalizationService.Instance[titleKey],
            SuggestedFileName = $"{NullWave.Helpers.FileNamer.ReplaceInvalid(vm.Username)}_{suffix}.jpg",
            DefaultExtension = "jpg",
            FileTypeChoices = new[]
            {
                new FilePickerFileType(LocalizationService.Instance["Picker_Type_Jpeg"]) { Patterns = new[] { "*.jpg", "*.jpeg" } },
                new FilePickerFileType(LocalizationService.Instance["Picker_Type_Png"]) { Patterns = new[] { "*.png" } }
            }
        });

        if (file == null) return;

        try
        {
            var liveSize = target.Bounds.Size;

            target.Measure(new Size(liveSize.Width, double.PositiveInfinity));
            target.Arrange(new Rect(new Point(0, 0), target.DesiredSize));
            target.UpdateLayout();

            const double scale = 2.0;
            var pixelSize = new PixelSize(
                Math.Max(1, (int)(target.DesiredSize.Width * scale)),
                Math.Max(1, (int)(target.DesiredSize.Height * scale)));

            // Enlarged by a brush, not by the bitmap's DPI: with a DPI, Avalonia scales what is inside a box with a shadow twice.
            var ext = Path.GetExtension(file.Path.LocalPath).ToLowerInvariant();
            var isJpeg = ext is ".jpg" or ".jpeg";
            var area = new Rect(pixelSize.ToSize(1));
            using var bitmap = new RenderTargetBitmap(pixelSize);
            CardMenuButton.IsVisible = false; // a button makes no sense in a picture (its opacity is animated, so that would come too late)
            try
            {
                using var context = bitmap.CreateDrawingContext();
                if (isJpeg && Background is { } background) context.FillRectangle(background, area); // JPEG has no transparency: round corners would be black
                context.FillRectangle(new VisualBrush(target) { Stretch = Stretch.Fill }, area);
            }
            finally { CardMenuButton.IsVisible = true; }

            // Back to its own place: the parent lays it out again.
            target.InvalidateMeasure();
            (target.GetVisualParent() as Layoutable)?.InvalidateArrange();

            await using var outStream = await file.OpenWriteAsync();

            if (isJpeg)
            {
                using var pngMs = new MemoryStream();
                bitmap.Save(pngMs, PngBitmapEncoderOptions.Default);
                pngMs.Position = 0;
                using var sk = SkiaSharp.SKBitmap.Decode(pngMs);
                using var jpg = sk.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 92);
                jpg.SaveTo(outStream);
            }
            else
            {
                bitmap.Save(outStream, PngBitmapEncoderOptions.Default);
            }

            vm.TriggerExportSuccessToast();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to export profile card.");
            ToastService.Instance.Show(LocalizationService.Instance["Toast_Export_Failed"], ToastType.Error);
        }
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