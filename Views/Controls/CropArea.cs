using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using NullWave.Helpers;

namespace NullWave.Views.Controls;

/// <summary>Shows a picture with a crop rectangle on it. Drag inside to move, a side or corner to resize;
/// with the keyboard the arrows move it and Shift+arrows resize it.</summary>
public class CropArea : Control
{
    private const double Grab = 14;

    private Bitmap? _picture;
    private CropRect _crop = CropRect.Full;
    private (int X, int Y)? _handle;
    private Point _pressed;
    private CropRect _atPress;

    public CropArea() => Focusable = true;

    public Bitmap? Picture { get => _picture; set { _picture = value; InvalidateVisual(); } }
    public CropRect Crop { get => _crop; set { _crop = value; InvalidateVisual(); } }
    /// <summary>Width/Height the crop must keep, in fractions of the picture; null = free.</summary>
    public double? Ratio { get; set; }
    public bool ShowCrop { get; set; } = true;

    /// <summary>The user changed the crop. The flag is true while a drag is still going on.</summary>
    public event Action<CropRect, bool>? Changed;

    /// <summary>Where the picture is drawn: as large as fits, centred.</summary>
    private Rect PictureArea()
    {
        if (_picture == null) return default;
        var size = _picture.PixelSize;
        var scale = Math.Min(Bounds.Width / size.Width, Bounds.Height / size.Height);
        double w = size.Width * scale, h = size.Height * scale;
        return new Rect((Bounds.Width - w) / 2, (Bounds.Height - h) / 2, w, h);
    }

    private Rect CropOn(Rect area) => new(area.X + _crop.Left * area.Width, area.Y + _crop.Top * area.Height,
        _crop.Width * area.Width, _crop.Height * area.Height);

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); // so the whole control takes the pointer
        if (_picture == null) return;
        var area = PictureArea();
        context.DrawImage(_picture, area);
        if (!ShowCrop) return;

        var crop = CropOn(area);
        var shade = new SolidColorBrush(Colors.Black, 0.6);
        context.FillRectangle(shade, new Rect(area.Left, area.Top, area.Width, Math.Max(0, crop.Top - area.Top)));
        context.FillRectangle(shade, new Rect(area.Left, crop.Bottom, area.Width, Math.Max(0, area.Bottom - crop.Bottom)));
        context.FillRectangle(shade, new Rect(area.Left, crop.Top, Math.Max(0, crop.Left - area.Left), crop.Height));
        context.FillRectangle(shade, new Rect(crop.Right, crop.Top, Math.Max(0, area.Right - crop.Right), crop.Height));

        var line = new Pen(Brushes.White, IsFocused ? 2 : 1);
        context.DrawRectangle(line, crop);
        var thirds = new Pen(new SolidColorBrush(Colors.White, 0.35), 1);
        for (var i = 1; i < 3; i++)
        {
            var x = crop.Left + crop.Width * i / 3;
            var y = crop.Top + crop.Height * i / 3;
            context.DrawLine(thirds, new Point(x, crop.Top), new Point(x, crop.Bottom));
            context.DrawLine(thirds, new Point(crop.Left, y), new Point(crop.Right, y));
        }
        foreach (var x in new[] { crop.Left, crop.Center.X, crop.Right })
            foreach (var y in new[] { crop.Top, crop.Center.Y, crop.Bottom })
                if (x != crop.Center.X || y != crop.Center.Y)
                    context.FillRectangle(Brushes.White, new Rect(x - 4, y - 4, 8, 8));
    }

    private (int, int)? HandleAt(Point p)
    {
        var crop = CropOn(PictureArea());
        if (!crop.Inflate(Grab).Contains(p)) return null;
        var x = Math.Abs(p.X - crop.Left) <= Grab ? -1 : Math.Abs(p.X - crop.Right) <= Grab ? 1 : 0;
        var y = Math.Abs(p.Y - crop.Top) <= Grab ? -1 : Math.Abs(p.Y - crop.Bottom) <= Grab ? 1 : 0;
        return (x, y);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!ShowCrop || _picture == null) return;
        Focus();
        _pressed = e.GetPosition(this);
        _atPress = _crop;
        _handle = HandleAt(_pressed);
        if (_handle != null) e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var p = e.GetPosition(this);
        if (_handle is not { } handle)
        {
            Cursor = new Cursor(HandleAt(p) switch
            {
                null => StandardCursorType.Arrow,
                (0, 0) => StandardCursorType.SizeAll,
                (_, 0) => StandardCursorType.SizeWestEast,
                (0, _) => StandardCursorType.SizeNorthSouth,
                (-1, -1) or (1, 1) => StandardCursorType.TopLeftCorner,
                _ => StandardCursorType.TopRightCorner,
            });
            return;
        }
        var area = PictureArea();
        // Measured from where the drag began, so the handle stays under the pointer after hitting an edge.
        Move(_atPress, handle.X, handle.Y, (p.X - _pressed.X) / area.Width, (p.Y - _pressed.Y) / area.Height, dragging: true);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_handle == null) return;
        e.Pointer.Capture(null); // ends the drag below
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_handle == null) return;
        _handle = null;
        Changed?.Invoke(_crop, false);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var (dx, dy) = e.Key switch { Key.Left => (-0.01, 0.0), Key.Right => (0.01, 0.0), Key.Up => (0.0, -0.01), Key.Down => (0.0, 0.01), _ => (0.0, 0.0) };
        if (dx == 0 && dy == 0 || !ShowCrop) { base.OnKeyDown(e); return; }
        var resize = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        Move(_crop, resize && dx != 0 ? 1 : 0, resize && dy != 0 ? 1 : 0, dx, dy, dragging: false);
        e.Handled = true;
    }

    private void Move(CropRect from, int x, int y, double dx, double dy, bool dragging)
    {
        var next = from.Drag(x, y, dx, dy, Ratio);
        if (next == _crop) return;
        Crop = next;
        Changed?.Invoke(next, dragging);
    }

    protected override void OnGotFocus(FocusChangedEventArgs e) { base.OnGotFocus(e); InvalidateVisual(); }
    protected override void OnLostFocus(FocusChangedEventArgs e) { base.OnLostFocus(e); InvalidateVisual(); }
}
