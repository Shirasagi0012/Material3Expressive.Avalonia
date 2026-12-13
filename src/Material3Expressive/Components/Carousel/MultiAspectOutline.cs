using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Material3Expressive.Foundation.Rendering;
using SkiaSharp;

namespace Material3Expressive.Components;

// The UI fallback is shared with a normal surface. A composition-bound border
// samples the same mask rectangle as the clip and draws after the item content.
internal sealed class MultiAspectOutline : SurfaceOutline
{
    private MaskCache? _cache;
    private Func<Rect>? _bounds;
    private Action<IGeometryContext, Rect>? _shape;

    internal void SetCompositionBounds(Func<Rect>? bounds, Action<IGeometryContext, Rect>? shape = null)
    {
        _bounds = bounds;
        _shape = shape;
        InvalidateVisual();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _cache?.Dispose();
        _cache = null;
        base.OnDetachedFromVisualTree(e);
    }

    public override void Render(DrawingContext context)
    {
        if (_bounds is null || BorderBrush is not ISolidColorBrush brush)
        {
            base.Render(context);
            return;
        }
        if (BorderThickness.Top <= 0 || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var color = brush.Color;
        context.Custom(new BorderOperation((_cache ??= new()).Retain(), Bounds.Size, _bounds, _shape,
            CornerRadius, (float)BorderThickness.Top, (float)LayoutHelper.GetLayoutScale(this),
            Color.FromArgb((byte)Math.Round(color.A * brush.Opacity), color.R, color.G, color.B)));
    }

    // BorderCache lives for the attachment, not just a single draw record. The
    // compositor can finish a previously submitted frame after UI detachment.
    private sealed class MaskCache : IDisposable
    {
        private int _references = 1;
        internal PathBorderMask Mask { get; } = new();
        internal MaskCache Retain()
        {
            Interlocked.Increment(ref _references);
            return this;
        }
        public void Dispose()
        {
            if (Interlocked.Decrement(ref _references) == 0) Mask.Dispose();
        }
    }

    private sealed class BorderOperation(MaskCache cache, Size layout, Func<Rect> bounds, Action<IGeometryContext, Rect>? shape,
        CornerRadius corners, float thickness, float scale, Color color) : ICustomDrawOperation
    {
        private Rect _last;
        private SKBitmap? _colored;
        private SKRect _area;
        public Rect Bounds => new(layout);
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Dispose()
        {
            _colored?.Dispose();
            cache.Dispose();
        }

        public void Render(ImmediateDrawingContext context)
        {
            var rect = bounds();
            if (rect.Width <= 0 || rect.Height <= 0) return;
            var minimum = MathF.Min((float)layout.Width * scale, (float)layout.Height * scale);
            var stroke = MathF.Min(MathF.Ceiling(thickness * scale), MathF.Ceiling(minimum / 2));
            var fill = stroke * 2 > minimum;
            using var lease = (context.TryGetFeature<ISkiaSharpApiLeaseFeature>()
                ?? throw new NotSupportedException("Material carousel masking requires Avalonia.Skia.")).Lease();
            var canvas = lease.SkCanvas;
            using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
            canvas.Save();
            try
            {
                canvas.Scale(1 / scale);
                if (_colored is null || rect != _last)
                {
                    using var path = shape is null
                        ? PathBorderMask.RoundedPath(rect.Size, rect.Position, corners, scale)
                        : SkiaOutline.Create(shape, rect, scale);
                    _area = path.Bounds;
                    if (_area.Width <= 0 || _area.Height <= 0) return;
                    if (fill && shape is not null)
                    {
                        paint.Color = new SKColor(color.R, color.G, color.B, color.A);
                        canvas.DrawPath(path, paint);
                        return;
                    }
                    var alpha = cache.Mask.Rasterize(path, stroke, scale, fill, layout);
                    if (_colored is null || _colored.Width != alpha.Width || _colored.Height != alpha.Height)
                    {
                        _colored?.Dispose();
                        _colored = new SKBitmap(alpha.Width, alpha.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                    }
                    // Filtering a tinted bitmap and tinting a filtered Alpha8
                    // mask give different coverage along curved edges.
                    PathBorderMask.Tint(alpha, color, _colored.GetPixels(), _colored.RowBytes);
                    _colored.NotifyPixelsChanged();
                    _last = rect;
                }
                var source = SKRect.Create(MathF.Ceiling(_area.Width), MathF.Ceiling(_area.Height));
                var destination = SKRect.Create(_area.Left, _area.Top, source.Width, source.Height);
                canvas.DrawBitmap(_colored, source, destination, new SKSamplingOptions(SKFilterMode.Linear), paint);
            }
            finally { canvas.Restore(); }
        }
    }

    // The immutable MaterialShape writer is shared with the clip. Border.kt
    // needs the same commands in physical pixels for its inverse-path erase.
    private sealed class SkiaOutline : IGeometryContext
    {
        private readonly SKPathBuilder _builder = new();
        private static SKPoint Local(Point point) => new((float)point.X, (float)point.Y);
        internal static SKPath Create(Action<IGeometryContext, Rect> draw, Rect bounds, float density)
        {
            using var path = new SkiaOutline();
            draw(path, new Rect(bounds.Size));
            using var source = path._builder.Detach();
            return ShapeGeometry.Transform(source, Matrix.CreateTranslation(bounds.X, bounds.Y), density);
        }
        public void Dispose() => _builder.Dispose();
        public void SetFillRule(FillRule fillRule) => _builder.FillType = SKPathFillType.Winding;
        public void BeginFigure(Point startPoint, bool isFilled) => _builder.MoveTo(Local(startPoint));
        public void EndFigure(bool isClosed) { if (isClosed) _builder.Close(); }
        public void LineTo(Point point, bool isStroked) => _builder.LineTo(Local(point));
        public void CubicBezierTo(Point first, Point second, Point end, bool isStroked) =>
            _builder.CubicTo(Local(first), Local(second), Local(end));
        public void QuadraticBezierTo(Point control, Point end, bool isStroked) =>
            _builder.QuadTo(Local(control), Local(end));
        public void ArcTo(Point point, Size size, double angle, bool large, SweepDirection sweep, bool isStroked) =>
            _builder.ArcTo(new SKPoint((float)size.Width, (float)size.Height), (float)angle,
                large ? SKPathArcSize.Large : SKPathArcSize.Small,
                sweep == SweepDirection.Clockwise ? SKPathDirection.Clockwise : SKPathDirection.CounterClockwise,
                Local(point));
    }
}
