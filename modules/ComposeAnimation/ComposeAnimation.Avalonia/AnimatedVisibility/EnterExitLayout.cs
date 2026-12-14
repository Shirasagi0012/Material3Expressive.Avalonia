using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace ComposeAnimation;

/// <summary>Measures full content and applies a persistent Motion to this particular visual tree.</summary>
internal sealed class EnterExitLayout : Control, ILookaheadLayoutPolicy
{
    private VeilLayer? _veil;
    private Size _layoutSize;
    private readonly MatrixTransform _transform = new();
    private readonly AnimationSampleObservable<double> _opacitySamples = new(1);
    private readonly AnimationSampleObservable<Matrix> _transformSamples = new(Matrix.Identity);
    private IDisposable? _opacityContribution;
    private IDisposable? _transformContribution;
    internal EnterExitSurface Surface { get; } = new();
    internal EnterExitMotion? Motion { get; private set; }
    internal Size MeasuredContentSize { get; private set; }

    internal EnterExitLayout()
    {
        LookaheadLayout.RegisterInherited(this);
        VisualChildren.Add(Surface);
        LogicalChildren.Add(Surface);
    }

    internal void SetMotion(EnterExitMotion? motion)
    {
        if (ReferenceEquals(Motion, motion)) return;
        if (Motion is { } previous)
        {
            previous.MeasureInvalidated -= InvalidateMeasure;
            previous.ArrangeInvalidated -= InvalidateArrange;
            previous.VisualInvalidated -= ApplyVisuals;
        }

        _opacityContribution?.Dispose();
        _transformContribution?.Dispose();
        _opacityContribution = null;
        _transformContribution = null;
        RemoveVeil();
        Surface.Clip = null;
        Motion = motion;
        if (motion is { })
        {
            motion.MeasureInvalidated += InvalidateMeasure;
            motion.ArrangeInvalidated += InvalidateArrange;
            motion.VisualInvalidated += ApplyVisuals;

            ApplyOpacity(motion.Opacity);
            _transformSamples.Publish(Matrix.Identity);

            _opacityContribution = Surface.Bind(
                OpacityProperty,
                _opacitySamples,
                BindingPriority.Animation);
            _transformContribution = _transform.Bind(
                MatrixTransform.MatrixProperty,
                _transformSamples,
                BindingPriority.Animation);
        }
        else ApplyOpacity(1);

        Surface.RenderTransform = motion is null ? null : _transform;
        Surface.RenderTransformOrigin = motion is null
            ? RelativePoint.Center
            : new RelativePoint(0, 0, RelativeUnit.Absolute);

        ClipToBounds = false;
        InvalidateMeasure();
    }

    IEnumerable<Control> ILookaheadLayoutNode.LookaheadChildren => [Surface];

    LookaheadMeasureResult ILookaheadLayoutPolicy.MeasureLayout(LookaheadMeasureContext context, LookaheadConstraints constraints)
    {
        LookaheadPlaceable content = context.Measure(Surface, constraints);
        if (context.Phase == LookaheadLayoutPhase.Target)
        {
            return context.Layout(content.DesiredSize,
                placement => placement.Arrange(content, new Rect(placement.FinalSize)));
        }

        MeasuredContentSize = content.DesiredSize;

        Motion?.ConfigureAnimations(
            MeasuredContentSize,
            targetContentSize: context.TryGetTarget(Surface, out LookaheadLayoutResult target) ? target.DesiredSize : null,
            LayoutHelper.GetLayoutScale(this), UseLayoutRounding);

        return context.Layout(
            size: constraints.Constrain(Motion?.GetAnimatedSize(MeasuredContentSize) ?? MeasuredContentSize),
            placement => {
                Size size = Motion?.ChangesSize == true ? MeasuredContentSize : placement.FinalSize;
                Point offset = Motion?.GetContentOffset(placement.FinalSize) ?? default;
                _layoutSize = placement.FinalSize;
                placement.Arrange(content, new Rect(offset, size));
                Motion?.CapturePlacement();
                ApplyVisuals();
            });
    }

    private void ApplyOpacity(double opacity)
    {
        // EnterExitTransition.kt uses one graphics layer for the whole subtree.
        // Avalonia pushes a visual's opacity before its render options, so the
        // parent must request the layer. Otherwise custom Skia draws ignore it.
        bool? group = opacity is > 0 and < 1 ? true : null;
        if (RenderOptions.GetRequiresFullOpacityHandling(this) != group)
            RenderOptions.SetRequiresFullOpacityHandling(this, group);
        _opacitySamples.Publish(opacity);
    }

    private void ApplyVisuals()
    {
        if (Motion is not { } motion) return;
        ApplyOpacity(motion.Opacity);
        var origin = new Point(motion.TransformOrigin.X * MeasuredContentSize.Width,
            motion.TransformOrigin.Y * MeasuredContentSize.Height);
        var transform = Matrix.CreateTranslation(-origin.X, -origin.Y)
          * Matrix.CreateScale(motion.Scale, motion.Scale)
          * Matrix.CreateTranslation(origin.X + motion.SlideOffset.X, origin.Y + motion.SlideOffset.Y);
        _transformSamples.Publish(transform);

        // EnterExitTransition.kt puts a parent veil outside both the graphics layer
        // and the size clip. A local veil is drawn last inside the moving layer.
        var veil = motion.Veil;
        var parentVeil = veil.A > 0 && motion.VeilMatchesParent;
        ClipToBounds = motion.ClipsToBounds && !parentVeil;
        if (parentVeil && motion.ClipsToBounds)
        {
            var position = Surface.Bounds.Position;
            var toLayout = transform * Matrix.CreateTranslation(position.X, position.Y);
            // Our content transform consists solely of translations and uniform scale.
            // In those coordinates the viewport is still an axis-aligned rectangle.
            var clip = toLayout.TryInvert(out var inverse) ? new Rect(_layoutSize).TransformToAABB(inverse) : default;
            if (Surface.Clip is RectangleGeometry geometry) geometry.Rect = clip;
            else Surface.Clip = new RectangleGeometry(clip);
        }
        else if (Surface.Clip is not null) Surface.Clip = null;

        ApplyVeil(veil, parentVeil);
    }

    private void ApplyVeil(Color color, bool parentVeil)
    {
        if (_veil is { } old && (old.MatchesParent != parentVeil || color.A == 0)) RemoveVeil();
        if (color.A == 0) return;
        if (_veil is null)
        {
            _veil = new VeilLayer(parentVeil);
            if (parentVeil)
            {
                VisualChildren.Add(_veil);
                LayoutUpdated += PositionVeil;
            }
            else Surface.ShowVeil(_veil, true);
        }
        _veil.Color = color;
        PositionVeil(this, EventArgs.Empty);
    }

    private void RemoveVeil()
    {
        if (_veil is not { } veil) return;
        _veil = null;
        if (veil.MatchesParent)
        {
            LayoutUpdated -= PositionVeil;
            VisualChildren.Remove(veil);
        }
        else Surface.ShowVeil(veil, false);
    }

    private void PositionVeil(object? sender, EventArgs args)
    {
        if (_veil is not { } veil) return;
        var rect = new Rect(Surface.Bounds.Size);
        if (veil.MatchesParent)
        {
            // The immediate host is AnimatedVisibility, AnimateEnterExit or ContentSlot.
            var parent = this.GetVisualParent()?.GetVisualParent();
            rect = parent?.TransformToVisual(this) is { } matrix
                ? new Rect(parent.Bounds.Size).TransformToAABB(matrix) : default;
        }
        veil.Measure(rect.Size);
        veil.Arrange(rect);
    }

    internal sealed class VeilLayer : Control
    {
        private readonly SolidColorBrush _brush = new();
        internal bool MatchesParent { get; }
        internal Color Color
        {
            get => _brush.Color;
            set
            {
                if (_brush.Color == value) return;
                _brush.Color = value;
                InvalidateVisual();
            }
        }

        internal VeilLayer(bool matchesParent)
        {
            MatchesParent = matchesParent;
            IsHitTestVisible = false;
            ZIndex = int.MaxValue;
        }

        public override void Render(DrawingContext context) => context.FillRectangle(_brush, new Rect(Bounds.Size));
    }

    protected override Size MeasureOverride(Size availableSize)
        => LookaheadPolicyRuntime.MeasureActual(this, this, LookaheadPolicyRuntime.ActualPhase(this),
            LookaheadConstraints.AtMost(availableSize));

    protected override Size ArrangeOverride(Size finalSize) => LookaheadPolicyRuntime.ArrangeActual(this, finalSize);

    protected override Size MeasureCore(Size availableSize)
        => LookaheadLayout.TryMeasureCore(this, availableSize, out Size desired) ? desired : base.MeasureCore(availableSize);

    protected override void ArrangeCore(Rect finalRect)
    {
        if (LookaheadLayout.TryArrangeCore(this, finalRect, out Rect bounds)) Bounds = bounds;
        else base.ArrangeCore(finalRect);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == VisualParentProperty) LookaheadLayout.VisualParentChanged(this);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LookaheadLayout.Forget(this);
        base.OnDetachedFromVisualTree(e);
    }
}
