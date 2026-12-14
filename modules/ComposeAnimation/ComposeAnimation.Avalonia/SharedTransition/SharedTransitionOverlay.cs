using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

internal class SharedOverlayItem
{
    internal SharedTransitionContent Source = null!;
    internal SharedTransitionContent Target = null!;
    internal VisualBrush? SourceBrush;
    internal VisualBrush TargetBrush = null!;
    internal Rect Rect;
    internal double PreviewScale = 1;
    internal double Fade;
    internal bool Clip;
    internal CornerRadius ClipRadius;
    internal int Depth;
    internal double ZIndex;
    internal SharedOverlayItem? Parent;
    internal Size RestingSize;
    internal Transition<int>.TransitionAnimationState<double>? FadeAnimation;
    internal bool ReadyToDraw = true;
    internal bool Remeasures => Source is SharedBounds { Remeasures: true } || Target is SharedBounds { Remeasures: true };
}

internal sealed class SharedOverlayFlight(SharedTransitionMotion motion) : SharedOverlayItem
{
    internal SharedTransitionMotion Motion { get; } = motion;
    internal bool BoundsLive;
    internal PropertyChangedEventHandler? BoundsChanged;
    internal PropertyChangedEventHandler? FadeChanged;
    internal SharedTransitionHandoff? PendingHandoff;
}

internal sealed class SharedTransitionOverlay : Control
{
    private readonly List<SharedOverlayItem> _items = [];
    private int _brushes;
    private int _renders;
    private double _renderMs;

    public SharedTransitionOverlay() => IsHitTestVisible = false;
    internal IReadOnlyList<SharedOverlayItem> Items => _items;
    internal int BrushCount => _brushes;
    internal double MeanMs => _renders == 0 ? 0 : _renderMs / _renders;
    internal bool Active => _items.Count > 0;

    internal void ResetMetrics() { _brushes = 0; _renders = 0; _renderMs = 0; }

    internal VisualBrush CreateBrush(Visual visual)
    {
        _brushes++;
        // Skia's decal tile discards the antialiased fringe of a fractional
        // destination. Mirror the edge texels inside the rectangle's own coverage.
        return new VisualBrush(visual) { Stretch = Stretch.Fill, TileMode = TileMode.FlipXY };
    }

    internal static void InvalidateBrush(VisualBrush brush, Visual visual)
    {
        brush.Visual = null;
        brush.Visual = visual;
    }

    internal void Add(SharedOverlayItem item)
    {
        _items.Add(item);
        InvalidateVisual();
    }

    internal void Remove(SharedOverlayItem item)
    {
        if (_items.Remove(item)) InvalidateVisual();
    }

    internal void Clear()
    {
        _items.Clear();
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (_items.Count == 0) return;
        var start = Stopwatch.GetTimestamp();
        var density = LayoutHelper.GetLayoutScale(this);
        foreach (var item in _items.OrderBy(i => i.Depth).ThenBy(i => i.ZIndex))
        {
            if (!item.ReadyToDraw) continue;
            var rect = item.Rect;
            var scale = item.PreviewScale;
            if (scale == 0) continue;
            if (item is SharedOverlayFlight { Remeasures: false })
            {
                // SharedContentNode measures the layer with fixed integer pixel constraints.
                // Its top-left remains fractional until the overlay draws it.
                double Pixels(double value) => Math.Max(0, Math.Floor(value * density / scale + .5)) * scale / density;
                rect = new Rect(rect.TopLeft, new Size(Pixels(rect.Width), Pixels(rect.Height)));
            }
            using var mirror = scale < 0 ? context.PushTransform(
                Matrix.CreateScale(-1, -1) * Matrix.CreateTranslation(rect.Position * 2)) : default;
            if (scale < 0) rect = new Rect(rect.TopLeft, rect.Size * -1);
            if (rect.Width <= 0 || rect.Height <= 0) continue;
            IDisposable? clip = null;
            if (item.Parent is { Clip: true } parent)
            {
                var radius = ScaleRadius(parent.ClipRadius, parent.RestingSize, parent.Rect);
                clip = context.PushClip(new RoundedRect(parent.Rect, radius.TopLeft, radius.TopRight,
                    radius.BottomRight, radius.BottomLeft));
            }
            using (clip)
            {
                if (item.SourceBrush is { } from && item.Fade < 1)
                    Draw(item.Source, from, 1 - item.Fade);
                if (item.Fade > 0)
                    Draw(item.Target, item.TargetBrush, item.Fade);

                void Draw(SharedTransitionContent endpoint, VisualBrush brush, double alpha)
                {
                    var content = rect;
                    var crop = false;
                    if (item is SharedOverlayFlight && endpoint is SharedBounds { Remeasures: false } bounds &&
                        brush.Visual is { } visual)
                    {
                        content = bounds.ContentRect(rect, visual.Bounds.Size, density / Math.Abs(scale));
                        crop = bounds.ContentScale == SharedContentScale.Crop;
                    }
                    using var cropClip = crop ? context.PushClip(rect) : default;
                    // A partially transparent layer composites the content as a group.
                    // Its allocation covers the physical pixels touched by the measured bounds.
                    using var layer = alpha < 1 ? context.PushRenderOptions(new RenderOptions
                        { RequiresFullOpacityHandling = true }) : default;
                    double Floor(double v) => Math.Floor(v * density) / density;
                    double Ceil(double v) => Math.Ceiling(v * density) / density;
                    using var limit = alpha < 1 && !rect.Contains(content) ? context.PushClip(new Rect(
                        new Point(Floor(rect.Left), Floor(rect.Top)), new Point(Ceil(rect.Right), Ceil(rect.Bottom)))) : default;
                    using var opacity = alpha < 1 ? context.PushOpacity(alpha) : default;
                    context.DrawRectangle(brush, null, content);
                }
            }
        }
        _renderMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        _renders++;
    }

    private static CornerRadius ScaleRadius(CornerRadius radius, Size resting, Rect rect)
    {
        var sx = resting.Width <= 0 ? 1 : rect.Width / resting.Width;
        var sy = resting.Height <= 0 ? 1 : rect.Height / resting.Height;
        return new CornerRadius(radius.TopLeft * sx, radius.TopRight * sx, radius.BottomRight * sy, radius.BottomLeft * sy);
    }
}
