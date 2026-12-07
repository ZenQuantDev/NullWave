using System;
using QRCoder;
using SkiaSharp;

namespace NullWave.Helpers.Imaging;

/// <summary>
/// Draws a QR code in NullWave's style: round dots in a dark accent gradient, rounded corner squares and a small
/// wave badge in the middle. Stays dark-on-white (contrast above 7:1) so any phone camera reads it; the badge covers
/// about 4% of the code, well inside what error-correction level Q (25%) recovers.
/// </summary>
internal static class QrArt
{
    public const QRCodeGenerator.ECCLevel Level = QRCodeGenerator.ECCLevel.Q;
    private const int Quiet = 4; // QRCoder's default quiet zone, in modules

    /// <summary>PNG bytes; <paramref name="accent"/> tints the dots and fills the badge.</summary>
    public static byte[] RenderPng(QRCodeData data, int px, SKColor accent)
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

        if (badge > 0) DrawBadge(canvas, (b0 + Quiet) * px, badge * px, accent);

        using var png = surface.Snapshot().Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    /// <summary>Badge side in modules (odd, about a fifth of the code); none on codes too small to spare it.</summary>
    internal static int BadgeSize(int inner) => inner < 25 ? 0 : (inner / 5) | 1;

    internal static bool InFinder(int x, int y, int inner) =>
        (x < 7 && y < 7) || (x >= inner - 7 && y < 7) || (x < 7 && y >= inner - 7);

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

    // White rounded tile, accent disc, white wave: the NullWave mark.
    private static void DrawBadge(SKCanvas canvas, float left, float side, SKColor accent)
    {
        using var white = new SKPaint { IsAntialias = true, Color = SKColors.White };
        using var fill = new SKPaint { IsAntialias = true, Color = accent };
        using var wave = new SKPaint
        {
            IsAntialias = true, Color = SKColors.White, Style = SKPaintStyle.Stroke,
            StrokeWidth = side * 0.09f, StrokeCap = SKStrokeCap.Round,
        };
        canvas.DrawRoundRect(new SKRect(left, left, left + side, left + side), side * 0.28f, side * 0.28f, white);
        var c = left + side / 2;
        canvas.DrawCircle(c, c, side * 0.4f, fill);

        using var path = new SKPath();
        var w = side * 0.5f;
        var h = side * 0.12f;
        path.MoveTo(c - w / 2, c);
        for (var i = 0; i < 2; i++) // two humps: up, down
        {
            var x0 = c - w / 2 + i * w / 2;
            path.CubicTo(x0 + w / 8, c - h * (i == 0 ? 1 : -1) * 1.4f, x0 + w * 3 / 8, c - h * (i == 0 ? 1 : -1) * 1.4f, x0 + w / 2, c);
        }
        canvas.DrawPath(path, wave);
    }
}
