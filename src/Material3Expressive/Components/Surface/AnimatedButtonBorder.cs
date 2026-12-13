using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Material3Expressive.Foundation.Rendering;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

// ToggleButton.kt animateBorderStrokeAsState: width FastSpatial, solid ink DefaultEffects.
internal sealed class AnimatedButtonBorder : IDisposable
{
    private readonly MaterialSurface _surface;
    private readonly SurfaceOutline _outline;
    private readonly AnimationChildScope _motion;
    private readonly Animatable<float> _width;
    private readonly Animatable<Color> _color;
    private BrushSnapshotObserver? _ink;
    private bool _pending;

    private float TargetWidth => _surface.BorderBrush is null ? 0 : (float)_surface.BorderThickness.Left;
    private Color TargetColor
    {
        get
        {
            if (_surface.BorderBrush is not ISolidColorBrush brush) return default;
            var color = brush.Color;
            // Compose animates the resolved SolidColor, including its alpha.
            var alpha = (byte)Math.Clamp(MathF.Floor(color.A * (float)brush.Opacity + .5f), 0, 255);
            return Color.FromArgb(alpha, color.R, color.G, color.B);
        }
    }

    internal AnimatedButtonBorder(MaterialSurface surface, SurfaceOutline outline, AnimationScope parent)
    {
        _surface = surface; _outline = outline; _motion = parent.CreateChild("Toggle border");
        _width = new Animatable<float>(new FloatConverter(), TargetWidth, VisibilityThresholds.Float);
        _color = new Animatable<Color>(new ColorConverter(), TargetColor, default);
        Paint();
    }

    internal void Update()
    {
        if (_motion.Lifetime.IsCancellationRequested) return;
        BrushSnapshotObserver.Track(ref _ink, _surface.BorderBrush, Update);
        if (_pending) return;
        _pending = true;
        _ = _motion.Launch(async ct =>
        {
            if (!await _motion.WaitForNextFrameAsync(ct)) return;
            _pending = false;
            if (ButtonSurfaceState.GetBorderWidthAnimation(_surface) is not { } widthSpec
                || ButtonSurfaceState.GetBorderColorAnimation(_surface) is not { } colorSpec
                || !(widthSpec.Stiffness > 0) || !(colorSpec.Stiffness > 0)) return;
            var width = TargetWidth;
            var color = TargetColor;
            if (_width.TargetValue != width)
                // Spring<Dp> without an explicit threshold uses Dp.VisibilityThreshold (0.4).
                _ = _motion.Launch(c => _width.AnimateToAsync(_motion, width, new ComposeAnimation.Runtime.SpringSpec<float>(widthSpec.DampingRatio, widthSpec.Stiffness, .4f), block: _ => Paint(), cancellationToken: c), "Border width");
            if (_color.TargetValue != color)
                _ = _motion.Launch(c => _color.AnimateToAsync(_motion, color, new ComposeAnimation.Runtime.SpringSpec<Color>(colorSpec.DampingRatio, colorSpec.Stiffness), block: _ => Paint(), cancellationToken: c), "Border ink");
            Paint();
        }, "Border composition");
    }

    private void Paint()
    {
        // ToggleButton.kt returns null for animatedWidth <= 0.dp, before
        // Foundation's hairline rule. Keep positive widths continuous until render.
        var width = Math.Max(0, _width.Value);
        _outline.BorderThickness = new Thickness(width);
        _surface.UpdateOutlineCornerRadius();
        _outline.BorderBrush = _surface.BorderBrush is ISolidColorBrush or null ? new ImmutableSolidColorBrush(_color.Value) : _surface.BorderBrush;
    }

    public void Dispose()
    {
        BrushSnapshotObserver.Track(ref _ink, null, Update);
        _motion.Dispose();
    }
}
