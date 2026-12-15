// Portions translated from AndroidX TimePicker.kt (f3ed195f0c9e).
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).
// AndroidX TimePicker.kt drawSelector: Clear -> content -> Xor -> line/dot -> DstOver.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Material3Expressive.Foundation.Rendering;
using SkiaSharp;

namespace Material3Expressive.Components;

internal sealed partial class ClockFace
{
    internal static readonly StyledProperty<IBrush?> SelectedTextBrushProperty =
        AvaloniaProperty.Register<ClockFace, IBrush?>(nameof(SelectedTextBrush));
    public IBrush? SelectedTextBrush { get => GetValue(SelectedTextBrushProperty); set => SetValue(SelectedTextBrushProperty, value); }
    internal static readonly StyledProperty<double> TrackWidthProperty = AvaloniaProperty.Register<ClockFace, double>(nameof(TrackWidth));
    public double TrackWidth { get => GetValue(TrackWidthProperty); set => SetValue(TrackWidthProperty, value); }

    private void DrawSelector(DrawingContext context, bool beforeContent)
    {
        if (SelectorBrush is not { } selector || SelectedTextBrush is not { } text) return;
        context.Custom(new SelectorDrawOperation(Bounds.Size, Density, SelectorPosition, SelectorRadius,
            (float)CenterSize / 2, (float)TrackWidth, _position, beforeContent ? Brushes.Black : selector, beforeContent ? null : text));
    }

    private sealed class ClockSelectorOverlay : Control
    {
        private readonly ClockFace _owner;
        private BrushSnapshotObserver? _selectorInk, _textInk;
        static ClockSelectorOverlay() => AffectsRender<ClockSelectorOverlay>(SelectorBrushProperty, SelectedTextBrushProperty,
            CenterSizeProperty, HandleSizeProperty, TrackWidthProperty);
        public ClockSelectorOverlay(ClockFace owner)
        {
            _owner = owner;
            // The post-content pass has its own retained render list. Forward its inputs so
            // replacement AND mutable brush changes invalidate that list while the clock is idle.
            foreach (var property in new AvaloniaProperty[] { SelectorBrushProperty, SelectedTextBrushProperty, CenterSizeProperty, HandleSizeProperty, TrackWidthProperty })
                this.Bind(property, owner.GetObservable(property));
        }
        public override void Render(DrawingContext context) => _owner.DrawSelector(context, beforeContent: false);
        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == SelectorBrushProperty)
                BrushSnapshotObserver.Track(ref _selectorInk, GetValue(SelectorBrushProperty), InvalidateVisual, includePatterns: true);
            if (change.Property == SelectedTextBrushProperty)
                BrushSnapshotObserver.Track(ref _textInk, GetValue(SelectedTextBrushProperty), InvalidateVisual, includePatterns: true);
        }
    }

    private sealed class SelectorDrawOperation(Size size, float scale, Point position, float radius,
        float centerRadius, float trackWidth, float angle, IBrush selector, IBrush? text) : ICustomDrawOperation
    {
        private readonly (IImmutableBrush Brush, IDisposable? Content) _selector = Snapshot(selector);
        private readonly (IImmutableBrush Brush, IDisposable? Content)? _label = text is null ? null : Snapshot(text);

        private static (IImmutableBrush, IDisposable?) Snapshot(IBrush brush)
        {
            if (brush is not ISceneBrush scene) return (brush.ToImmutable(), null);
            var content = scene.CreateContent();
            return ((IImmutableBrush?)content ?? Brushes.Transparent, content);
        }

        public Rect Bounds { get; } = new(size);
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Dispose()
        {
            _selector.Content?.Dispose();
            _label?.Content?.Dispose();
        }

        public void Render(ImmediateDrawingContext context)
        {
            var skia = context.TryGetFeature<ISkiaSharpApiLeaseFeature>()
                ?? throw new NotSupportedException("Material TimePicker requires the Avalonia.Skia renderer.");
            var x = (float)position.X * scale;
            var y = (float)position.Y * scale;
            var r = radius * scale;
            var center = new SKPoint((float)size.Width * scale / 2, (float)size.Height * scale / 2);
            var end = new SKPoint(x - r * MathF.Cos(angle), y - r * MathF.Sin(angle));
            using var paint = new SKPaint { IsAntialias = true, StrokeWidth = trackWidth * scale, StrokeCap = SKStrokeCap.Butt };

            // The default colors, including the pre-content clear, need no intermediate layer.
            if (_selector.Brush is ISolidColorBrush solid && (_label is null || _label.Value.Brush is ISolidColorBrush))
            {
                using var lease = skia.Lease();
                var canvas = lease.SkCanvas;
                canvas.Scale(1 / scale);
                paint.Color = Ink(solid, lease.CurrentOpacity);
                paint.BlendMode = _label is null ? SKBlendMode.Clear : SKBlendMode.Xor;
                canvas.DrawCircle(x, y, r, paint);
                if (_label is null) return;
                paint.BlendMode = SKBlendMode.SrcOver;
                canvas.DrawLine(center, end, paint);
                canvas.DrawCircle(center, centerRadius * scale, paint);
                paint.Color = Ink((ISolidColorBrush)_label.Value.Brush, lease.CurrentOpacity);
                paint.BlendMode = SKBlendMode.DstOver;
                canvas.DrawCircle(x, y, r, paint);
                return;
            }

            using var builder = new SKPathBuilder();
            builder.AddCircle(x, y, r);
            using var handle = builder.Detach();
            Fill(handle, _selector.Brush, SKBlendMode.Xor);
            builder.MoveTo(center);
            builder.LineTo(end);
            using var segment = builder.Detach();
            paint.Style = SKPaintStyle.Stroke;
            if (trackWidth == 0) paint.StrokeWidth = 1; // Skia hairline in device pixels.
            using var track = paint.GetFillPath(segment);
            paint.Style = SKPaintStyle.Fill;
            Fill(track, _selector.Brush, SKBlendMode.SrcOver);
            builder.AddCircle(center.X, center.Y, centerRadius * scale);
            using var dot = builder.Detach();
            Fill(dot, _selector.Brush, SKBlendMode.SrcOver);
            Fill(handle, _label!.Value.Brush, SKBlendMode.DstOver);

            // Avalonia owns brush transforms, stops and tiling. Establish a device-space
            // mask, then release the Skia lease before asking Avalonia to fill the dial.
            void Fill(SKPath mask, IImmutableBrush brush, SKBlendMode mode)
            {
                if (mask.IsEmpty) return;
                paint.BlendMode = mode;
                using (var lease = skia.Lease())
                {
                    var canvas = lease.SkCanvas;
                    if (brush is ISolidColorBrush ink)
                    {
                        canvas.Scale(1 / scale);
                        paint.Color = Ink(ink, lease.CurrentOpacity);
                        canvas.DrawPath(mask, paint);
                        return;
                    }
                    paint.Color = SKColors.White;
                    canvas.Scale(1 / scale);
                    if (mode == SKBlendMode.SrcOver) canvas.Save();
                    else canvas.SaveLayer(mask.Bounds, paint);
                    canvas.ClipPath(mask, SKClipOperation.Intersect, true);
                }
                try { context.DrawRectangle(brush, null, Bounds); }
                finally
                {
                    using var lease = skia.Lease();
                    lease.SkCanvas.Restore();
                }
            }
        }

        private static SKColor Ink(ISolidColorBrush brush, double opacity)
        {
            var color = brush.Color;
            return new(color.R, color.G, color.B,
                (byte)Math.Clamp(Math.Round(color.A * (brush.Opacity * opacity), MidpointRounding.AwayFromZero), 0, 255));
        }
    }
}
