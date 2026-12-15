// SearchBar.kt / SearchBarLayout, physical-pixel desktop layout. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Controls.Templates;
using Avalonia.Data.Converters;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

internal sealed class InlineSearchBarLayout : Panel
{
    public static readonly StyledProperty<double> VerticalPaddingProperty =
        FullScreenSearchBarLayout.VerticalPaddingProperty.AddOwner<InlineSearchBarLayout>();
    public double VerticalPadding { get => GetValue(VerticalPaddingProperty); set => SetValue(VerticalPaddingProperty, value); }

    public static readonly FuncMultiValueConverter<object?, MaterialShape?> SurfaceShape = new(values =>
        values is [float progress, MaterialShape shape] && progress < 1 ? shape : null);
    public static readonly FuncMultiValueConverter<object?, CornerRadius> SurfaceCorners = new(values =>
        values is [float progress, CornerRadius corners, double fieldHeight] && progress < 1
            ? corners == CornerShape.Full ? new CornerRadius(fieldHeight / 2 * (1 - progress)) : corners
            : default);

    public static readonly FuncValueConverter<float, IControlTemplate?, IControlTemplate?> ResultsTemplate =
        new((progress, template) => progress > 0 ? template : null);

    private Rect _surface, _input, _results;
    static InlineSearchBarLayout() => AffectsMeasure<InlineSearchBarLayout>(VerticalPaddingProperty);

    protected override Size MeasureOverride(Size availableSize)
    {
        var owner = (InlineSearchBar)TemplatedParent!;
        var scale = (float)LayoutHelper.GetLayoutScale(this);
        int Px(double dip) => MathUtils.DipToPx((float)dip, scale);
        var progress = owner.ExpansionProgress;

        // Avalonia has no intrinsic measurement pass. Query the actual input presenter at
        // unconstrained width and then at the parent's width before applying its final slot.
        var input = Children[1];
        input.Measure(new Size(double.PositiveInfinity, availableSize.Height));
        var preferredWidth = input.DesiredSize.Width;
        input.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        var preferredHeight = input.DesiredSize.Height;
        var boundedWidth = double.IsFinite(availableSize.Width);
        var boundedHeight = double.IsFinite(availableSize.Height);
        if (progress > 0 && (!boundedWidth || !boundedHeight))
            throw new InvalidOperationException("Expanding an InlineSearchBar requires a finite available width and height.");

        var maxWidth = Px(boundedWidth ? availableSize.Width : preferredWidth);
        var minWidth = double.IsNaN(owner.Width) ? Math.Min(Px(owner.MinWidth), maxWidth) : maxWidth;
        var startWidth = Math.Clamp(Px(preferredWidth), minWidth, maxWidth);
        var verticalPadding = Px(VerticalPadding);
        var top = Px(owner.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty).Top) + verticalPadding;
        var maxHeight = boundedHeight ? Px(availableSize.Height) : top + Px(preferredHeight);
        var minHeight = double.IsNaN(owner.Height) ? Math.Min(Px(owner.MinHeight), maxHeight) : maxHeight;
        var inputHeight = Math.Clamp(Px(preferredHeight), minHeight, maxHeight);
        var multiplier = owner.BackMultiplier;
        startWidth = MathUtils.LerpRoundToInt(startWidth, MathUtils.RoundToInt(maxWidth * SearchBar.PredictiveBackMinScale), multiplier);
        var startHeight = MathUtils.LerpRoundToInt(top + inputHeight, MathUtils.RoundToInt(maxHeight * SearchBar.PredictiveBackMinScale), multiplier);
        var animatedMinWidth = MathUtils.LerpRoundToInt(startWidth, maxWidth, progress);
        var height = MathUtils.LerpRoundToInt(startHeight, maxHeight, progress);
        var surfaceY = MathUtils.LerpRoundToInt(top, 0, progress);
        var resultsY = top + inputHeight + MathUtils.LerpRoundToInt(0, verticalPadding, progress);

        // The input chooses the actual width from [animatedMinWidth, maxWidth].
        // A slot that fills its available width can already be full width when collapsed.
        input.Measure(new Size(availableSize.Width, inputHeight / scale));
        var width = Math.Clamp(Px(input.DesiredSize.Width), animatedMinWidth, maxWidth);
        input.Measure(new Size(width / scale, inputHeight / scale));
        var surfaceHeight = Math.Max(0, height - surfaceY);
        Children[0].Measure(new Size(width / scale, surfaceHeight / scale));
        var results = Children[2];
        results.Measure(new Size(width / scale, boundedHeight ? Math.Max(0, maxHeight - top - inputHeight - verticalPadding) / scale : double.PositiveInfinity));
        var minMargin = Px(SearchBar.PredictiveBackMinMargin);
        var logicalDirection = (owner.FromLeftEdge ? 1 : -1) * (FlowDirection == Avalonia.Media.FlowDirection.LeftToRight ? 1 : -1);
        var x = MathUtils.RoundToInt((maxWidth * .05f - minMargin) * (1f - progress) * multiplier * logicalDirection);
        var maxOffsetY = Math.Clamp((maxHeight - height) / 2 - minMargin, 0, Px(SearchBar.PredictiveBackMaxOffsetY));
        var delta = (float)owner.BackTouchDelta * scale;
        var y = maxHeight == 0 ? 0 : MathUtils.RoundToInt(
            MathUtils.LerpRoundToInt(0, maxOffsetY, Math.Abs(delta) / maxHeight) * multiplier * Math.Sign(delta));
        _surface = new Rect(x / scale, (y + surfaceY) / scale, width / scale, surfaceHeight / scale);
        _input = new Rect(x / scale, (y + top) / scale, width / scale, inputHeight / scale);
        _results = new Rect(x / scale, (y + resultsY) / scale, width / scale, results.DesiredSize.Height);
        return new Size(width / scale, height / scale);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Children[0].Arrange(_surface);
        Children[1].Arrange(_input);
        Children[2].Arrange(_results);
        return finalSize;
    }
}
