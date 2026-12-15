/*
 * Portions translated from AndroidX RadioButton.kt, Copyright 2021 The Android Open Source Project.
 * Licensed under the Apache License, Version 2.0 (http://www.apache.org/licenses/LICENSE-2.0).
 * Fixed baseline: docs/upstream-baseline.json; RadioButtonImpl / RadioButtonTokens v0_117.
 */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Interaction;
using SkiaSharp;

namespace Material3Expressive.Components;

// Template part: paint and animation only. Native RadioButton owns selection, grouping and automation.
internal sealed class RadioButtonIndicator : Control
{
    public static readonly StyledProperty<MaterialInteractionSource?> InteractionSourceProperty =
        AvaloniaProperty.Register<RadioButtonIndicator, MaterialInteractionSource?>(nameof(InteractionSource));
    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }
    private readonly MaterialInteractionSource _localSource = new();
    private MaterialInteractionController? _interaction;

    public static readonly StyledProperty<double> IndicatorSizeProperty =
        AvaloniaProperty.Register<RadioButtonIndicator, double>(nameof(IndicatorSize), 20);
    public double IndicatorSize { get => GetValue(IndicatorSizeProperty); set => SetValue(IndicatorSizeProperty, value); }
    public static readonly StyledProperty<double> StateLayerSizeProperty =
        AvaloniaProperty.Register<RadioButtonIndicator, double>(nameof(StateLayerSize));
    public double StateLayerSize { get => GetValue(StateLayerSizeProperty); set => SetValue(StateLayerSizeProperty, value); }
    public static readonly StyledProperty<double> SelectedDotRadiusProperty =
        AvaloniaProperty.Register<RadioButtonIndicator, double>(nameof(SelectedDotRadius));
    public double SelectedDotRadius { get => GetValue(SelectedDotRadiusProperty); set => SetValue(SelectedDotRadiusProperty, value); }

    static RadioButtonIndicator()
    {
        AffectsMeasure<RadioButtonIndicator>(IndicatorSizeProperty);
        AffectsRender<RadioButtonIndicator>(IndicatorSizeProperty);
    }

    public static readonly StyledProperty<Foundation.Motion.SpringSpec?> DotAnimationProperty =
        AvaloniaProperty.Register<RadioButtonIndicator, Foundation.Motion.SpringSpec?>(nameof(DotAnimation));
    public Foundation.Motion.SpringSpec? DotAnimation { get => GetValue(DotAnimationProperty); set => SetValue(DotAnimationProperty, value); }
    public static readonly StyledProperty<Foundation.Motion.SpringSpec?> ColorAnimationProperty =
        AvaloniaProperty.Register<RadioButtonIndicator, Foundation.Motion.SpringSpec?>(nameof(ColorAnimation));
    public Foundation.Motion.SpringSpec? ColorAnimation { get => GetValue(ColorAnimationProperty); set => SetValue(ColorAnimationProperty, value); }

    public static readonly StyledProperty<bool?> IsCheckedProperty = AvaloniaProperty.Register<RadioButtonIndicator, bool?>(nameof(IsChecked), false);
    public bool? IsChecked { get => GetValue(IsCheckedProperty); set => SetValue(IsCheckedProperty, value); }
    public static readonly StyledProperty<RadioButtonColors?> ColorsProperty = AvaloniaProperty.Register<RadioButtonIndicator, RadioButtonColors?>(nameof(Colors));
    public RadioButtonColors? Colors { get => GetValue(ColorsProperty); set => SetValue(ColorsProperty, value); }
    public static readonly StyledProperty<Color> SelectedColorProperty = AvaloniaProperty.Register<RadioButtonIndicator, Color>(nameof(SelectedColor));
    public Color SelectedColor { get => GetValue(SelectedColorProperty); set => SetValue(SelectedColorProperty, value); }
    public static readonly StyledProperty<Color> UnselectedColorProperty = AvaloniaProperty.Register<RadioButtonIndicator, Color>(nameof(UnselectedColor));
    public Color UnselectedColor { get => GetValue(UnselectedColorProperty); set => SetValue(UnselectedColorProperty, value); }
    public static readonly StyledProperty<Color> DisabledSelectedColorProperty = AvaloniaProperty.Register<RadioButtonIndicator, Color>(nameof(DisabledSelectedColor));
    public Color DisabledSelectedColor { get => GetValue(DisabledSelectedColorProperty); set => SetValue(DisabledSelectedColorProperty, value); }
    public static readonly StyledProperty<Color> DisabledUnselectedColorProperty = AvaloniaProperty.Register<RadioButtonIndicator, Color>(nameof(DisabledUnselectedColor));
    public Color DisabledUnselectedColor { get => GetValue(DisabledUnselectedColorProperty); set => SetValue(DisabledUnselectedColorProperty, value); }

    private AnimationChildScope? _attachScope;
    private Animatable<float>? _dotRadius;
    private Animatable<Color>? _color;
    private bool _pending, _colorsEnabled;
    internal float DotRadius { get; private set; }
    internal Color PaintedColor { get; private set; }
    private float RadiusTarget => IsChecked == true ? (float)SelectedDotRadius : 0;
    private Color ColorTarget => (IsEffectivelyEnabled, IsChecked == true) switch
    {
        (true, true) => Colors?.SelectedColor ?? SelectedColor,
        (true, false) => Colors?.UnselectedColor ?? UnselectedColor,
        (false, true) => Colors?.DisabledSelectedColor ?? DisabledSelectedColor,
        _ => Colors?.DisabledUnselectedColor ?? DisabledUnselectedColor,
    };

    protected override Size MeasureOverride(Size availableSize) => new(IndicatorSize, IndicatorSize);
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TemplatedParent is RadioButton owner)
        {
            var interaction = MaterialInteraction.GetOrCreate(owner);
            interaction.IsRippleBounded = false;
            interaction.RippleRadius = StateLayerSize / 2;
            _interaction = interaction;
            interaction.ConnectSource(InteractionSource ?? _localSource);
        }
        var motion = _attachScope = AnimationScope.CreateAttachment(this, "RadioButton indicator");
        _dotRadius = new Animatable<float>(new FloatConverter(), RadiusTarget, VisibilityThresholds.Float);
        _color = new Animatable<Color>(new ColorConverter(), ColorTarget, default);
        _colorsEnabled = IsEffectivelyEnabled;
        motion.SubscribeValue(_dotRadius, value => { DotRadius = value; InvalidateVisual(); });
        motion.SubscribeValue(_color, value => { PaintedColor = value; InvalidateVisual(); });
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _interaction?.ConnectSource(null);
        _interaction = null;
        _attachScope?.Dispose(); _attachScope = null;
        _dotRadius = null;
        _color = null;
        _pending = false;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == StateLayerSizeProperty && _interaction is not null)
            _interaction.RippleRadius = StateLayerSize / 2;
        if (change.Property == InteractionSourceProperty && _interaction is { } interaction)
        {
            interaction.ConnectSource(InteractionSource ?? _localSource);
            interaction.ResetSourceIndication();
        }
        if (change.Property == SelectedDotRadiusProperty || change.Property == DotAnimationProperty || change.Property == ColorAnimationProperty ||
            change.Property == IsCheckedProperty || change.Property == IsEffectivelyEnabledProperty ||
            change.Property == ColorsProperty || change.Property.PropertyType == typeof(Color)) UpdateTargets();
    }


    private void UpdateTargets()
    {
        if (!this.IsAttachedToVisualTree() || _pending || _attachScope is not { } motion
            || motion.Lifetime.IsCancellationRequested) return;
        _pending = true;
        // animate*AsState retargets after recomposition. Coalesce property/token changes in that frame.
        _ = motion.Launch(async ct =>
        {
            if (!await motion.WaitForNextFrameAsync(ct)) return;
            _pending = false;
            if (_dotRadius is not { } dot || _color is not { } color) return;
            var radiusTarget = RadiusTarget;
            if (dot.TargetValue != radiusTarget && DotAnimation is { } spatial)
            {
                _ = motion.Launch(async token =>
                {
                    // Fixed AnimateAsState.restartAnimation cancels its previous job before animateTo.
                    await dot.StopAsync();
                    if (token.IsCancellationRequested) return;
                    // The supplied motion-scheme spring has no Dp threshold: vectorization uses 0.01,
                    // rather than animateDpAsState's unused default dpDefaultSpring (0.1 DIP).
                    await dot.AnimateToAsync(motion, radiusTarget, new SpringSpec<float>(spatial.DampingRatio, spatial.Stiffness, 0.01f), cancellationToken: token);
                }, "RadioButton dot radius");
            }
            var colorTarget = ColorTarget;
            // Disabled removes animateColorAsState; re-enabling creates a fresh state at its target.
            var animate = IsEffectivelyEnabled && _colorsEnabled;
            if (animate && ColorAnimation is null) return;
            _colorsEnabled = IsEffectivelyEnabled;
            if (animate ? color.TargetValue == colorTarget : !color.IsRunning && color.Value == colorTarget && color.TargetValue == colorTarget) return;
            var effects = ColorAnimation;
            _ = motion.Launch(async token =>
            {
                await color.StopAsync();
                if (token.IsCancellationRequested) return;
                if (animate) await color.AnimateToAsync(motion, colorTarget, new SpringSpec<Color>(effects!.Value.DampingRatio, effects.Value.Stiffness), cancellationToken: token);
                else await color.SnapToAsync(colorTarget);
            }, "RadioButton color");
        }, "RadioButton targets");
    }

    public override void Render(DrawingContext context)
    {
        var scale = (float)Avalonia.Layout.LayoutHelper.GetLayoutScale(this);
        context.Custom(new RadioDrawOperation(new Rect(Bounds.Size), scale, (float)IndicatorSize, PaintedColor, DotRadius));
    }

    private sealed class RadioDrawOperation(Rect bounds, float scale, float indicatorSize, Color color, float dotRadius) : ICustomDrawOperation
    {
        public Rect Bounds { get; } = bounds;
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Dispose() { }
        public void Render(ImmediateDrawingContext context)
        {
            var feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>()
                ?? throw new NotSupportedException("Material RadioButton requires the Avalonia.Skia renderer.");
            using var lease = feature.Lease();
            var canvas = lease.SkCanvas;
            canvas.Save();
            try
            {
                // Preserve Compose's Float physical-pixel arithmetic before the DIP transform.
                canvas.Scale(1 / scale);
                var strokeWidth = 2 * scale;
                var center = indicatorSize * scale / 2;
                using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = strokeWidth,
                    Color = new SKColor(color.R, color.G, color.B,
                        (byte)Math.Clamp(Math.Round(color.A * lease.CurrentOpacity, MidpointRounding.AwayFromZero), 0, 255)) };
                Circle(center - strokeWidth / 2);
                // Accepted baseline deviation: do not turn a negative painted radius into an oval.
                // Keep the spring state and timing intact; a sub-1-DIP rebound paints no dot.
                var paintedRadius = dotRadius * scale - strokeWidth / 2;
                if (paintedRadius > 0)
                {
                    paint.Style = SKPaintStyle.Fill;
                    Circle(paintedRadius);
                }
                // Preserve Skiko's drawOval path and Float arithmetic for positive radii.
                void Circle(float radius)
                {
                    var first = center - radius;
                    var second = center + radius;
                    canvas.DrawOval(new SKRect(Math.Min(first, second), Math.Min(first, second),
                        Math.Max(first, second), Math.Max(first, second)), paint);
                }
            }
            finally { canvas.Restore(); }
        }
    }
}
