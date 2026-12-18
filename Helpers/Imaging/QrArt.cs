using System;
using Material.Icons;
using QRCoder;
using SkiaSharp;

namespace NullWave.Helpers.Imaging;

/// <summary>
/// Draws a QR code in NullWave's style: round dots in a dark accent gradient, rounded corner squares and the NullWave
/// logo (accent-gradient tile, white waveform) in the middle. Stays dark-on-white (contrast above 7:1) so any phone camera reads it; the badge covers
/// about 4% of the code, well inside what error-correction level Q (25%) recovers.
/// </summary>
internal static class QrArt
{
    public const QRCodeGenerator.ECCLevel Level = QRCodeGenerator.ECCLevel.Q;
    private const int Quiet = 4; // QRCoder's default quiet zone, in modules

    /// <summary>PNG bytes; <paramref name="accent"/> tints the dots, and both accents fill the logo badge.</summary>
    public static byte[] RenderPng(QRCodeData data, int px, SKColor accent, SKColor accent2)
    {
        var matrix = data.ModuleMatrix;
        var n = matrix.Count;
        var inner = n - 2 * Quiet;
        var size = n * px;

        using var surface = SKSurface.Create(new SKImageInfo(size, size));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);

        // Dark ends of the gradient: near-black, and the accent pulled far towards black.
        var deep = new SKColor((byte)(accent.Red * 0.3), (byte)(accent.Green * 0.3), (byte)(accent.Blue * 0.3));
        using var ink = new SKPaint
        {
            IsAntialias = true,
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(size, size),
                [new SKColor(0x14, 0x15, 0x1A), deep], SKShaderTileMode.Clamp),
        };

        var badge = BadgeSize(inner);
        var b0 = (inner - badge) / 2;
        for (var y = 0; y < inner; y++)
            for (var x = 0; x < inner; x++)
            {
                if (!matrix[y + Quiet][x + Quiet] || InFinder(x, y, inner) || InBadge(x, y, b0, badge)) continue;
                canvas.DrawCircle((x + Quiet + 0.5f) * px, (y + Quiet + 0.5f) * px, px * 0.46f, ink);
            }

        foreach (var (fx, fy) in new[] { (0, 0), (inner - 7, 0), (0, inner - 7) })
            DrawFinder(canvas, ink, (fx + Quiet) * px, (fy + Quiet) * px, px);

        if (badge > 0) DrawLogo(canvas, (b0 + Quiet) * px, badge * px, accent, accent2);

        using var png = surface.Snapshot().Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    /// <summary>Badge side in modules (odd, about a fifth of the code); none on codes too small to spare it.</summary>
    internal static int BadgeSize(int inner) => inner < 25 ? 0 : (inner / 5) | 1;

    /// <summary>True when the module at (x, y) is inside one of the three 7x7 corner finder squares of a QR code.</summary>
    internal static bool InFinder(int x, int y, int inner) =>
        (x < 7 && y < 7) || (x >= inner - 7 && y < 7) || (x < 7 && y >= inner - 7);

    /// <summary>True when the module is inside the centre badge area (false when there is no badge).</summary>
    internal static bool InBadge(int x, int y, int b0, int badge) =>
        badge > 0 && x >= b0 && x < b0 + badge && y >= b0 && y < b0 + badge;

    // 7x7 ring one module thick, then the 3x3 core, both rounded.
    private static void DrawFinder(SKCanvas canvas, SKPaint ink, float left, float top, int px)
    {
        using var ring = new SKPath { FillType = SKPathFillType.EvenOdd };
        // Radius under 1.7 modules, so the corner modules stay dark for scanners.
        ring.AddRoundRect(new SKRect(left, top, left + 7 * px, top + 7 * px), 1.4f * px, 1.4f * px);
        ring.AddRoundRect(new SKRect(left + px, top + px, left + 6 * px, top + 6 * px), 1.4f * px, 1.4f * px);
        canvas.DrawPath(ring, ink);
        canvas.DrawRoundRect(new SKRect(left + 2 * px, top + 2 * px, left + 5 * px, top + 5 * px), px, px, ink);
    }

    // The app's logo: a white margin, a rounded accent-gradient tile and the white Material "Waveform" glyph.
    private static readonly SKPath Waveform = SKPath.ParseSvgPathData(MaterialIconDataProvider.GetData(MaterialIconKind.Waveform));

    private static void DrawLogo(SKCanvas canvas, float left, float side, SKColor accent, SKColor accent2)
    {
        using var white = new SKPaint { IsAntialias = true, Color = SKColors.White };
        canvas.DrawRoundRect(new SKRect(left, left, left + side, left + side), side * 0.26f, side * 0.26f, white);

        var inset = side * 0.1f;
        var tile = new SKRect(left + inset, left + inset, left + side - inset, left + side - inset);
        using var fill = new SKPaint
        {
            IsAntialias = true,
            Shader = SKShader.CreateLinearGradient(new SKPoint(tile.Left, tile.MidY), new SKPoint(tile.Right, tile.MidY),
                [accent, accent2], SKShaderTileMode.Clamp),
        };
        canvas.DrawRoundRect(tile, tile.Width * 0.24f, tile.Width * 0.24f, fill);

        // The glyph's box is 24x24; it fills 64% of the tile, centred.
        var glyph = tile.Width * 0.64f;
        canvas.Save();
        canvas.Translate(tile.MidX - glyph / 2, tile.MidY - glyph / 2);
        canvas.Scale(glyph / 24f);
        canvas.DrawPath(Waveform, white);
        canvas.Restore();
    }
}
