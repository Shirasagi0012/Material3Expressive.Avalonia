// Border.kt drawGenericBorder, shared by Foundation and material3-ripple.
// Copyright The Android Open Source Project; Apache-2.0. Fixed baseline in docs/upstream-baseline.json.
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using SkiaSharp;

namespace Material3Expressive.Foundation.Rendering;

// UI-owned image and brush coordinates. The compositor owns its own PathBorderMask.
internal sealed class PathBorderDrawing : IDisposable
{
    private readonly PathBorderMask _mask = new();
    private WriteableBitmap? _image;
    private (PathGeometry Shape, Size Size, bool Mirror, float Scale, float Stroke, float? Inset, Color Color)? _shape;
    private (Rect Path, CornerRadius Corners, float Scale, float Stroke, Color Color)? _rounded;
    private Rect _source, _destination;

    internal void DrawShape(DrawingContext context, Visual owner, PathGeometry shape, IBrush brush,
        float scale, float stroke, float? focusInset = null)
    {
        // A reflected alpha bitmap is not the rasterization of the reflected path.
        // Restore physical coordinates before SkPathOps, then undo only the layout mirror on replay.
        var size = owner.Bounds.Size;
        var mirrored = owner.HasMirroredCoordinates();
        var mirror = mirrored ? new Matrix(-1, 0, 0, 1, size.Width, 0) : Matrix.Identity;
        var color = Tint(brush);
        var key = (shape, size, mirrored, scale, stroke, focusInset, color);
        if (_shape != key)
        {
            using var path = ShapeGeometry.ToSkiaPath(shape, scale, mirror);
            var bounds = path.Bounds;
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            if (focusInset is null)
            {
                // BorderLogic uses the physical path bounds, even outside the layout slot.
                var minimum = MathF.Min(bounds.Width, bounds.Height);
                stroke = MathF.Min(stroke, MathF.Ceiling(minimum / 2));
                if (stroke * 2 > minimum)
                {
                    context.DrawGeometry(brush, null, shape);
                    return;
                }
            }
            // A zero focus inset still issues the Clear hairline in material3-ripple.
            UpdateImage(path, color, scale, stroke, focusInset);
            _source = new Rect(0, 0, MathF.Ceiling(bounds.Width), MathF.Ceiling(bounds.Height));
            _destination = new Rect(bounds.Left / scale, bounds.Top / scale,
                MathF.Ceiling(bounds.Width) / scale, MathF.Ceiling(bounds.Height) / scale);
            _shape = key;
        }
        using var transform = context.PushTransform(mirror);
        Paint(context, brush);
    }

    internal void DrawRounded(DrawingContext context, Rect path, CornerRadius corners,
        IBrush brush, float scale, float stroke)
    {
        var color = Tint(brush);
        var key = (path, corners, scale, stroke, color);
        if (_rounded != key)
        {
            using var outline = RoundedRectangleGeometry.ToSkiaPath(path, corners, scale);
            UpdateImage(outline, color, scale, stroke, null);
            // The carousel positions the outline visual at the mask origin.
            _source = new Rect(0, 0, Math.Ceiling(path.Width * scale), Math.Ceiling(path.Height * scale));
            _destination = new Rect(_source.Size / scale);
            _rounded = key;
        }
        Paint(context, brush);
    }

    private static Color Tint(IBrush brush) => brush is ISolidColorBrush solid
        ? Color.FromArgb((byte)Math.Round(solid.Color.A * solid.Opacity), solid.Color.R, solid.Color.G, solid.Color.B)
        : Colors.White;

    private void UpdateImage(SKPath path, Color color, float scale, float stroke, float? focusInset)
    {
        ClearImage();
        var alpha = _mask.Rasterize(path, stroke, focusInset ?? 0, focusInset.HasValue);
        _image = new WriteableBitmap(new PixelSize(alpha.Width, alpha.Height), new Vector(96 * scale, 96 * scale),
            PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var target = _image.Lock();
        PathBorderMask.Tint(alpha, color, target.Address, target.RowBytes);
    }

    private void Paint(DrawingContext context, IBrush brush)
    {
        if (brush is ISolidColorBrush)
        {
            context.DrawImage(_image!, _source, _destination);
            return;
        }
        using var offset = context.PushTransform(Matrix.CreateTranslation(_destination.X, _destination.Y));
        using var mask = context.PushOpacityMask(new ImageBrush(_image!)
        {
            Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top
        }, new Rect(_destination.Size));
        if (_destination.Position != default) brush = PositionGradient(brush, _destination);
        context.FillRectangle(brush, new Rect(_destination.Size));
    }

    private static IBrush PositionGradient(IBrush brush, Rect destination)
    {
        // Compose sizes the shader to the ceil-sized cache, then translates the
        // canvas by -pathBounds.origin. Avalonia normally anchors it to the filled
        // rectangle instead. Preserve the shader's original coordinate system.
        if (brush is not IGradientBrush gradient) return brush;
        var origin = gradient.TransformOrigin.ToPixels(destination.Size);
        var transform = new ImmutableTransform(Matrix.CreateTranslation(-origin.X, -origin.Y)
            * (gradient.Transform?.Value ?? Matrix.Identity)
            * Matrix.CreateTranslation(origin.X - destination.X, origin.Y - destination.Y));
        var stops = gradient.GradientStops.Select(s => new ImmutableGradientStop(s.Offset, s.Color)).ToArray();
        return gradient switch
        {
            ILinearGradientBrush linear => new ImmutableLinearGradientBrush(stops, gradient.Opacity, transform,
                RelativePoint.TopLeft, gradient.SpreadMethod, linear.StartPoint, linear.EndPoint),
            IRadialGradientBrush radial => new RadialGradientBrush
            {
                GradientStops = [.. gradient.GradientStops.Select(s => new GradientStop(s.Color, s.Offset))],
                Opacity = gradient.Opacity, Transform = transform, TransformOrigin = RelativePoint.TopLeft,
                SpreadMethod = gradient.SpreadMethod, Center = radial.Center, GradientOrigin = radial.GradientOrigin,
                RadiusX = radial.RadiusX, RadiusY = radial.RadiusY
            },
            IConicGradientBrush conic => new ImmutableConicGradientBrush(stops, gradient.Opacity, transform,
                RelativePoint.TopLeft, gradient.SpreadMethod, conic.Center, conic.Angle),
            _ => brush
        };
    }

    internal void ClearImage()
    {
        _image?.Dispose();
        _image = null;
        _shape = null;
        _rounded = null;
    }

    public void Dispose()
    {
        ClearImage();
        _mask.Dispose();
    }
}
