using Avalonia;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using ComposeAnimation;

namespace Material3Expressive.Foundation.Rendering;

/// <summary>Bounds of a Skiko graphicsLayer with Auto compositing, scale and alpha.
/// Use on a dedicated, pixel-aligned layer with a replaceable ScaleTransform.</summary>
internal static class ScaledLayerClip
{
    internal static void Bind(AnimationScope scope, Layoutable layer)
    {
        var bounds = new RectangleGeometry();
        IDisposable? clip = null;
        layer.PropertyChanged += Changed;
        scope.Lifetime.Register(() =>
        {
            layer.PropertyChanged -= Changed;
            clip?.Dispose();
        });
        Update();

        void Changed(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == Visual.OpacityProperty || e.Property == Visual.BoundsProperty
                || e.Property == Visual.RenderTransformProperty || e.Property == Visual.RenderTransformOriginProperty)
                Update();
        }

        void Update()
        {
            // SkikoGraphicsLayer.requiresLayer: opaque content can overflow again.
            if (layer.Opacity >= 1)
            {
                clip?.Dispose();
                clip = null;
                return;
            }

            var size = layer.Bounds.Size;
            var pivot = layer.RenderTransformOrigin.ToPixels(size);
            var scale = layer.RenderTransform as ScaleTransform;
            var density = LayoutHelper.GetLayoutScale(layer);
            var x = scale?.ScaleX ?? 1;
            var y = scale?.ScaleY ?? 1;
            bounds.Rect = new Rect(size).Inflate(new Thickness(
                Outset(pivot.X, x), Outset(pivot.Y, y),
                Outset(size.Width - pivot.X, x), Outset(size.Height - pivot.Y, y)));

            // Keep an explicit template clip intact. ClipToBounds alone would
            // round fractional edges to nearest, truncating the outer pixel.
            clip ??= layer.Clip is null
                ? layer.SetValue(Visual.ClipProperty, bounds, BindingPriority.Animation)
                : layer.SetValue(Visual.ClipToBoundsProperty, true, BindingPriority.Animation);

            double Outset(double distance, double factor)
            {
                if (factor <= 0) return 0;
                var inset = distance * density * (1 - factor);
                return (inset - Math.Floor(inset)) / (factor * density);
            }
        }
    }
}
