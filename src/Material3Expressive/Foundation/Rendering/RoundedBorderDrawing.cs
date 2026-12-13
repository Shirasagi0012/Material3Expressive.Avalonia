using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace Material3Expressive.Foundation.Rendering;

// Foundation and material3-ripple Border.kt createRoundRectPath, for asymmetric corners.
// Keep the path with the draw record so a later UI rebuild cannot mutate it during replay.
internal sealed class RoundedBorderDrawing(Size size, CornerRadius corners, float scale, float stroke,
    float inset, Color color, double opacity) : ICustomDrawOperation
{
    private SKPath? _path;
    public Rect Bounds => new(size);
    public bool HitTest(Point point) => false;
    public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
    public void Dispose() => _path?.Dispose();

    private SKPath Path => _path ??= BorderPath();

    private SKPath BorderPath()
    {
        // SkiaBackedPath.addRoundRect uses counter-clockwise contours.
        SKPath Rounded(float amount) => RoundedRectangleGeometry.ToSkiaPath(new Rect(size), corners, scale,
            SKPathDirection.CounterClockwise, amount);
        if ((inset + stroke) * 2 >= (float)Math.Min(size.Width, size.Height) * scale) return Rounded(inset);
        using var outer = Rounded(inset);
        using var inner = Rounded(inset + stroke);
        return outer.Op(inner, SKPathOp.Difference)
            ?? throw new InvalidOperationException("Unable to subtract the inset rounded rectangle.");
    }

    private SKPaint Paint(double parentOpacity) => new()
    {
        IsAntialias = true,
        Color = new SKColor(color.R, color.G, color.B,
            (byte)Math.Clamp(color.A * opacity * parentOpacity, 0, 255))
    };

    // Keep the same conics at layout density when the backend exposes no Skia canvas.
    // The bitmap uses pixel units. Parent opacity is applied by DrawBitmap itself.
    internal Bitmap Rasterize()
    {
        var pixels = PixelSize.FromSize(size, scale);
        using var bitmap = new SKBitmap(pixels.Width, pixels.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        using var paint = Paint(1);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawPath(Path, paint);
        return new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, bitmap.GetPixels(),
            pixels, new Vector(96, 96), bitmap.RowBytes);
    }

    public void Render(ImmediateDrawingContext context)
    {
        if (inset * 2 >= (float)Math.Min(size.Width, size.Height) * scale) return;
        using var lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>()?.Lease();
        if (lease is null)
        {
            using var image = Rasterize();
            context.DrawBitmap(image, new Rect(image.Size / scale));
            return;
        }

        using var paint = Paint(lease.CurrentOpacity);
        var target = lease.SkCanvas;
        target.Save();
        try
        {
            target.Scale(1 / scale);
            target.DrawPath(Path, paint);
        }
        finally { target.Restore(); }
    }
}
