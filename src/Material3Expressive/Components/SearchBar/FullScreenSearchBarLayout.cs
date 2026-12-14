// SearchBar.kt / FullScreenSearchBarLayout, non-predictive desktop branch.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

internal sealed class FullScreenSearchBarLayout : ExpandedSearchBarLayout
{
    public static readonly AttachedProperty<Thickness> SafeDrawingProperty =
        AvaloniaProperty.RegisterAttached<FullScreenSearchBarLayout, ExpandedFullScreenSearchBar, Thickness>("SafeDrawing");
    public static Thickness GetSafeDrawing(ExpandedFullScreenSearchBar owner) => owner.GetValue(SafeDrawingProperty);

    // Only the theme default falls back to safeDrawing. A local WindowInsets
    // (including zero) or a later style still overrides this entire binding.
    public static IMultiValueConverter DefaultInsets { get; } = new FuncMultiValueConverter<object?, Thickness>(values =>
        values.OfType<Thickness>().FirstOrDefault(value => value != default));

    public static readonly StyledProperty<double> DefaultInputWidthProperty = AvaloniaProperty.Register<FullScreenSearchBarLayout, double>(nameof(DefaultInputWidth));
    public static readonly StyledProperty<double> DefaultInputHeightProperty = AvaloniaProperty.Register<FullScreenSearchBarLayout, double>(nameof(DefaultInputHeight));
    public static readonly StyledProperty<double> VerticalPaddingProperty = AvaloniaProperty.Register<FullScreenSearchBarLayout, double>(nameof(VerticalPadding));
    public static readonly StyledProperty<double> InputHorizontalPaddingProperty = AvaloniaProperty.Register<FullScreenSearchBarLayout, double>(nameof(InputHorizontalPadding));
    public static readonly StyledProperty<double> InputTopPaddingProperty = AvaloniaProperty.Register<FullScreenSearchBarLayout, double>(nameof(InputTopPadding));
    public double DefaultInputWidth { get => GetValue(DefaultInputWidthProperty); set => SetValue(DefaultInputWidthProperty, value); }
    public double DefaultInputHeight { get => GetValue(DefaultInputHeightProperty); set => SetValue(DefaultInputHeightProperty, value); }
    public double VerticalPadding { get => GetValue(VerticalPaddingProperty); set => SetValue(VerticalPaddingProperty, value); }
    public double InputHorizontalPadding { get => GetValue(InputHorizontalPaddingProperty); set => SetValue(InputHorizontalPaddingProperty, value); }
    public double InputTopPadding { get => GetValue(InputTopPaddingProperty); set => SetValue(InputTopPaddingProperty, value); }
    private Rect _surfaceBounds, _inputBounds, _contentBounds;
    private IDisposable? _shape, _alpha, _surfaceAlpha;
    private IDisposable? _pathContribution;
    private FullScreenSearchShape? _transitionShape;
    private double _shapeDensity;
    protected override bool BypassFlowDirectionPolicies => true;
    static FullScreenSearchBarLayout() => AffectsMeasure<FullScreenSearchBarLayout>(DefaultInputWidthProperty, DefaultInputHeightProperty, VerticalPaddingProperty, InputHorizontalPaddingProperty, InputTopPaddingProperty);

    protected override Size MeasureOverride(Size availableSize)
    {
        var owner = (ExpandedFullScreenSearchBar)TemplatedParent!;
        var contained = owner is ExpandedFullScreenContainedSearchBar;
        var scale = (float)LayoutHelper.GetLayoutScale(this);
        int Px(double value) => MathUtils.DipToPx((float)value, scale);
        var progress = Math.Clamp(Inputs.Progress, 0, 1);
        var windowWidth = Px(availableSize.Width);
        var windowHeight = Px(availableSize.Height);
        var collapsed = Inputs.Collapsed ?? default;
        var collapsedWidth = Px(collapsed.Width == 0 ? DefaultInputWidth : collapsed.Width);
        var collapsedHeight = Px(collapsed.Height == 0 ? DefaultInputHeight : collapsed.Height);
        var back = owner.Back;
        var backWidth = Math.Max(collapsedWidth, MathUtils.RoundToInt(windowWidth * SearchBar.PredictiveBackMinScale));
        var backHeight = Math.Max(collapsedHeight, MathUtils.RoundToInt(windowHeight * SearchBar.PredictiveBackMinScale));
        var endWidth = MathUtils.LerpRoundToInt(windowWidth, backWidth, back.Fraction);
        var endHeight = MathUtils.LerpRoundToInt(windowHeight, backHeight, back.Fraction);
        var width = contained ? endWidth : Math.Clamp(MathUtils.LerpRoundToInt(collapsedWidth, endWidth, progress), 0, windowWidth);
        var height = contained ? endHeight : Math.Clamp(MathUtils.LerpRoundToInt(collapsedHeight, endHeight, progress), 0, windowHeight);
        // Raw progress intentionally permits input-width overshoot while the surface uses clamped progress.
        var inputWidth = MathUtils.LerpRoundToInt(collapsedWidth, width - 2 * Px(InputHorizontalPadding), Inputs.Progress);
        var insets = owner.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty);
        var left = Px(insets.Left);
        var top = Px(insets.Top);
        var right = Px(insets.Right);
        var bottom = Px(insets.Bottom);
        var expandedTop = top + Px(InputTopPadding);
        var topPadding = MathUtils.LerpRoundToInt(0, expandedTop, Math.Min(progress, 1f - back.Fraction));
        var bottomPadding = contained ? Px(VerticalPadding) : MathUtils.LerpRoundToInt(0, Px(VerticalPadding), progress);
        var contentHeight = Math.Max(0, height - collapsedHeight - topPadding - bottomPadding);
        var surface = (MaterialSurface)Children[0];
        var input = (Border)Children[1];
        var content = (Border)Children[2];
        // Padding values are physical, but these descendants still use normal logical RTL layout.
        var rtl = owner.FlowDirection == Avalonia.Media.FlowDirection.RightToLeft;
        input.Padding = new Thickness((rtl ? right : left) / scale, 0, (rtl ? left : right) / scale, 0);
        content.Padding = new Thickness((rtl ? right : left) / scale, 0, (rtl ? left : right) / scale, bottom / scale);
        surface.Measure(new Size(width / scale, height / scale));
        input.Measure(new Size(inputWidth / scale, collapsedHeight / scale));
        content.Measure(new Size(width / scale, contentHeight / scale));
        var backX = 0;
        var backY = 0;
        if (back.Fraction > 0)
        {
            // FullScreenSearchBarLayout uses physical placement, even in RTL.
            // Keep the collapsed anchor inside the final, reduced surface.
            var margin = Px(SearchBar.PredictiveBackMinMargin);
            var edge = back.FromLeftEdge ? windowWidth - margin - backWidth : margin;
            var targetX = Math.Min(Math.Max(edge, Px(collapsed.Right) - backWidth), Px(collapsed.X));
            var space = Math.Max(0, (windowHeight - backHeight) / 2 - margin);
            var deltaY = (float)back.TouchDeltaY * scale;
            var travel = windowHeight == 0 ? 0 : MathUtils.LerpRoundToInt(0,
                Math.Min(space, Px(SearchBar.PredictiveBackMaxOffsetY)), Math.Abs(deltaY) / windowHeight);
            var targetY = Math.Min(expandedTop + Math.Sign(deltaY) * travel, Px(collapsed.Y));
            backX = MathUtils.LerpRoundToInt(0, targetX, back.Fraction);
            backY = MathUtils.LerpRoundToInt(0, targetY, back.Fraction);
        }
        var offsetX = contained ? backX : MathUtils.LerpRoundToInt(Px(collapsed.X), backX, progress);
        var offsetY = MathUtils.LerpRoundToInt(Px(collapsed.Y), backY, progress);
        // IntRect.center truncates its integer coordinate before conversion to Float.
        var collapsedCenter = (Px(collapsed.X) + Px(collapsed.Right)) / 2;
        var currentCenter = MathUtils.Lerp((float)collapsedCenter, offsetX + width / 2f, Inputs.Progress);
        _surfaceBounds = new Rect(offsetX / scale, (contained ? backY : offsetY) / scale, width / scale, height / scale);
        _inputBounds = new Rect(MathUtils.RoundToInt(currentCenter - inputWidth / 2f) / scale,
            (offsetY + topPadding) / scale, inputWidth / scale, collapsedHeight / scale);
        _contentBounds = new Rect(offsetX / scale, (offsetY + topPadding + collapsedHeight + bottomPadding) / scale,
            width / scale, content.DesiredSize.Height);
        // Core rebuilds the dialog subtree when switching between the default and an
        // explicit shape. Within the explicit branch it remembers the original outline.
        // Recapture just the outline here so the native editor and focus stay attached.
        if (_shapeDensity != scale || (_transitionShape is null) != (owner.Shape is null))
        {
            _transitionShape?.Dispose();
            _transitionShape = owner.Shape is { } collapsedShape ? new FullScreenSearchShape(collapsedShape) : null;
            _shapeDensity = scale;
            _pathContribution?.Dispose();
            _pathContribution = surface.SetValue(MaterialSurface.ShapeProperty, _transitionShape, BindingPriority.Animation);
        }
        if (_transitionShape is { } path) path.Expanded = Inputs.Progress >= .5f;
        // The default full shape is the repository's percentage-radius sentinel. Custom corners
        // switch at .5, as upstream only interpolates the identity CircleShape -> RectangleShape pair.
        var corners = owner.CornerRadius == CornerShape.Full
            ? new CornerRadius(DefaultInputHeight / 2 * Math.Max(1 - progress, back.Fraction))
            : progress < .5f ? owner.CornerRadius : default;
        _shape?.Dispose(); _shape = surface.SetValue(MaterialSurface.CornerRadiusProperty, corners, BindingPriority.Animation);
        _alpha?.Dispose(); _alpha = content.SetValue(OpacityProperty, (double)(contained ? owner.State?.ContentProgress ?? 0 : progress), BindingPriority.Animation);
        _surfaceAlpha?.Dispose(); _surfaceAlpha = surface.SetValue(OpacityProperty, contained ? (double)progress : 1d, BindingPriority.Animation);
        return availableSize;
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        Children[0].Arrange(_surfaceBounds);
        Children[1].Arrange(_inputBounds);
        Children[2].Arrange(_contentBounds);
        return finalSize;
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _shape?.Dispose(); _shape = null; _alpha?.Dispose(); _alpha = null;
        _surfaceAlpha?.Dispose(); _surfaceAlpha = null;
        _pathContribution?.Dispose(); _pathContribution = null;
        _transitionShape?.Dispose(); _transitionShape = null; _shapeDensity = 0;
        base.OnDetachedFromVisualTree(e);
    }
}
