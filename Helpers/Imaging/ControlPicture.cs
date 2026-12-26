using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using NullWave.Models;
using NullWave.Services;
using Serilog;

namespace NullWave.Helpers;

/// <summary>Turns a part of a window into a picture: the profile card, the pass, the yearly recap.</summary>
public static class ControlPicture
{
    /// <summary>The whole control as PNG, also what does not fit into the window. <paramref name="background"/> fills what the control leaves open.</summary>
    public static byte[] Png(Control target, double scale, IBrush? background = null)
    {
        target.Measure(new Size(target.Bounds.Width, double.PositiveInfinity));
        target.Arrange(new Rect(new Point(0, 0), target.DesiredSize));
        target.UpdateLayout();

        var pixelSize = new PixelSize(
            Math.Max(1, (int)(target.DesiredSize.Width * scale)),
            Math.Max(1, (int)(target.DesiredSize.Height * scale)));

        // Enlarged by a brush, not by the bitmap's DPI: with a DPI, Avalonia scales what is inside a box with a shadow twice.
        var area = new Rect(pixelSize.ToSize(1));
        using var bitmap = new RenderTargetBitmap(pixelSize);
        using (var context = bitmap.CreateDrawingContext())
        {
            if (background != null) context.FillRectangle(background, area);
            context.FillRectangle(new VisualBrush(target) { Stretch = Stretch.Fill }, area);
        }

        // Back to its own place: the parent lays it out again.
        target.InvalidateMeasure();
        (target.GetVisualParent() as Layoutable)?.InvalidateArrange();

        using var png = new MemoryStream();
        bitmap.Save(png, PngBitmapEncoderOptions.Default);
        return png.ToArray();
    }

    /// <summary>Saves the control as a JPEG or PNG the user picks. False when they cancelled or it failed (they were told).</summary>
    public static async Task<bool> SaveWithPicker(Window owner, Control target, string titleKey, string fileName, double scale = 2)
    {
        var loc = LocalizationService.Instance;
        var file = await owner.StorageProvider.SaveFileAsync(new FilePickerSaveOptions
        {
            Title = loc[titleKey],
            SuggestedFileName = fileName + ".jpg",
            DefaultExtension = "jpg",
            FileTypeChoices =
            [
                new FilePickerFileType(loc["Picker_Type_Jpeg"]) { Patterns = ["*.jpg", "*.jpeg"] },
                new FilePickerFileType(loc["Picker_Type_Png"]) { Patterns = ["*.png"] }
            ]
        });
        if (file == null) return false;

        try
        {
            var isJpeg = Path.GetExtension(file.Path.LocalPath).ToLowerInvariant() is ".jpg" or ".jpeg";
            var png = Png(target, scale, isJpeg ? owner.Background : null); // JPEG has no transparency: round corners would be black

            await using var outStream = await file.OpenWriteAsync();
            if (isJpeg)
            {
                using var sk = SkiaSharp.SKBitmap.Decode(png);
                using var jpg = sk.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 92);
                jpg.SaveTo(outStream);
            }
            else await outStream.WriteAsync(png);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not save a picture.");
            ToastService.Instance.Show(loc["Toast_Export_Failed"], ToastType.Error);
            return false;
        }
    }
}
