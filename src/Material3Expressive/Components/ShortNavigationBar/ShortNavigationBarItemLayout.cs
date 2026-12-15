using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

// NavigationItem.kt: TopIconOrIconOnlyMeasurePolicy / StartIconMeasurePolicy and
// placeIcon / placeLabelAndTopIcon / placeLabelAndStartIcon (not AnimatedMeasurePolicy).
internal sealed class ShortNavigationBarItemLayout : Panel
{
    public static readonly StyledProperty<Foundation.Motion.SpringSpec> IndicatorAnimationProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, Foundation.Motion.SpringSpec>(nameof(IndicatorAnimation));
    public Foundation.Motion.SpringSpec IndicatorAnimation { get => GetValue(IndicatorAnimationProperty); set => SetValue(IndicatorAnimationProperty, value); }
    public static readonly StyledProperty<bool> HasLabelProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, bool>(nameof(HasLabel));
    public static readonly StyledProperty<NavigationItemIconPosition> IconPositionProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, NavigationItemIconPosition>(nameof(IconPosition));
    public static readonly StyledProperty<float> SelectionProgressProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, float>(nameof(SelectionProgress));
    public static readonly StyledProperty<double> IndicatorWidthProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, double>(nameof(IndicatorWidth));
    public static readonly StyledProperty<double> IndicatorHeightProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, double>(nameof(IndicatorHeight));
    public static readonly StyledProperty<double> IconSizeProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, double>(nameof(IconSize));
    public static readonly StyledProperty<double> StartIndicatorHeightProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, double>(nameof(StartIndicatorHeight));
    public static readonly StyledProperty<double> StartIndicatorHorizontalPaddingProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, double>(nameof(StartIndicatorHorizontalPadding));
    public static readonly StyledProperty<double> TopItemVerticalPaddingProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, double>(nameof(TopItemVerticalPadding));
    public static readonly StyledProperty<double> IconLabelSpaceProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, double>(nameof(IconLabelSpace));
    public static readonly StyledProperty<CornerRadius> IndicatorShapeProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, CornerRadius>(nameof(IndicatorShape));
    public bool HasLabel { get => GetValue(HasLabelProperty); set => SetValue(HasLabelProperty, value); }
    public NavigationItemIconPosition IconPosition { get => GetValue(IconPositionProperty); set => SetValue(IconPositionProperty, value); }
    public float SelectionProgress { get => GetValue(SelectionProgressProperty); set => SetValue(SelectionProgressProperty, value); }
    public double IndicatorWidth { get => GetValue(IndicatorWidthProperty); set => SetValue(IndicatorWidthProperty, value); }
    public double IndicatorHeight { get => GetValue(IndicatorHeightProperty); set => SetValue(IndicatorHeightProperty, value); }
    public double IconSize { get => GetValue(IconSizeProperty); set => SetValue(IconSizeProperty, value); }
    public double StartIndicatorHeight { get => GetValue(StartIndicatorHeightProperty); set => SetValue(StartIndicatorHeightProperty, value); }
    public double StartIndicatorHorizontalPadding { get => GetValue(StartIndicatorHorizontalPaddingProperty); set => SetValue(StartIndicatorHorizontalPaddingProperty, value); }
    public double TopItemVerticalPadding { get => GetValue(TopItemVerticalPaddingProperty); set => SetValue(TopItemVerticalPaddingProperty, value); }
    public double IconLabelSpace { get => GetValue(IconLabelSpaceProperty); set => SetValue(IconLabelSpaceProperty, value); }
    public CornerRadius IndicatorShape { get => GetValue(IndicatorShapeProperty); set => SetValue(IndicatorShapeProperty, value); }
    public static readonly StyledProperty<double> ItemMinWidthProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, double>(nameof(ItemMinWidth), 48d);
    public double ItemMinWidth { get => GetValue(ItemMinWidthProperty); set => SetValue(ItemMinWidthProperty, value); }
    public static readonly StyledProperty<double> ItemMinHeightProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, double>(nameof(ItemMinHeight), 48d);
    public double ItemMinHeight { get => GetValue(ItemMinHeightProperty); set => SetValue(ItemMinHeightProperty, value); }
    public static readonly StyledProperty<double> TopIndicatorLabelSpacingProperty = AvaloniaProperty.Register<ShortNavigationBarItemLayout, double>(nameof(TopIndicatorLabelSpacing), 4d);
    public double TopIndicatorLabelSpacing { get => GetValue(TopIndicatorLabelSpacingProperty); set => SetValue(TopIndicatorLabelSpacingProperty, value); }
    internal Size MinimumSize { get; set; }
    private PixelSize _icon, _label, _indicator, _ripple;
    private double HorizontalPadding => IconPosition == NavigationItemIconPosition.Top ? (IndicatorWidth - IconSize) / 2 : StartIndicatorHorizontalPadding;
    private double VerticalPadding => ((IconPosition == NavigationItemIconPosition.Top ? IndicatorHeight : StartIndicatorHeight) - IconSize) / 2;

    static ShortNavigationBarItemLayout()
    {
        AffectsMeasure<ShortNavigationBarItemLayout>(HasLabelProperty, ItemMinWidthProperty, ItemMinHeightProperty, TopIndicatorLabelSpacingProperty, IconPositionProperty, SelectionProgressProperty, IndicatorWidthProperty,
            IndicatorHeightProperty, IconSizeProperty, StartIndicatorHeightProperty, StartIndicatorHorizontalPaddingProperty, TopItemVerticalPaddingProperty, IconLabelSpaceProperty);
        AffectsArrange<ShortNavigationBarItemLayout>(IndicatorShapeProperty);
    }

    protected override void OnMeasureInvalidated()
    {
        base.OnMeasureInvalidated();
        // Allocation fixes DesiredSize, so ordinary upward size-change propagation
        // cannot notify the bar when a content slot's intrinsic dimensions change.
        this.GetVisualAncestors().OfType<ShortNavigationBarItemsPanel>().FirstOrDefault()?.InvalidateMeasure();
    }

    internal int IntrinsicHeight(int width, double scale)
    {
        Children[2].IsVisible = HasLabel;
        Children[1].Measure(new Size(width / scale, double.PositiveInfinity));
        Children[2].Measure(new Size(width / scale, double.PositiveInfinity));
        var iconHeight = MathUtils.DipToPx(Children[1].DesiredSize.Height, scale);
        var labelHeight = HasLabel ? MathUtils.DipToPx(Children[2].DesiredSize.Height, scale) : 0;
        // The top policy includes these paddings even without a label.
        var content = IconPosition == NavigationItemIconPosition.Start && HasLabel
            ? Math.Max(iconHeight, labelHeight) + MathUtils.DipToPx((float)(VerticalPadding * 2), (float)scale)
            : iconHeight + labelHeight + MathUtils.DipToPx((float)(TopItemVerticalPadding * 2 + VerticalPadding * 2 + TopIndicatorLabelSpacing), (float)scale);
        return Math.Max(MathUtils.DipToPx((float)ItemMinHeight, (float)scale), content);
    }

    internal int IntrinsicWidth(int height, double scale)
    {
        Children[2].IsVisible = HasLabel;
        Children[1].Measure(new Size(double.PositiveInfinity, height / scale));
        Children[2].Measure(new Size(double.PositiveInfinity, height / scale));
        var iconWidth = MathUtils.DipToPx(Children[1].DesiredSize.Width, scale);
        var labelWidth = HasLabel ? MathUtils.DipToPx(Children[2].DesiredSize.Width, scale) : 0;
        // Only StartIconMeasurePolicy overrides maxIntrinsicWidth. The top/icon-only
        // default replays measure with DefaultIntrinsicMeasurable: the empty ripple
        // has intrinsic width zero even when measured with fixed width constraints.
        var content = IconPosition == NavigationItemIconPosition.Start && HasLabel
            ? iconWidth + labelWidth + MathUtils.DipToPx((float)(HorizontalPadding * 2 + IconLabelSpace), (float)scale)
            : labelWidth;
        return Math.Max(MathUtils.DipToPx((float)ItemMinWidth, (float)scale), content);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Children[2].IsVisible = HasLabel;
        var scale = LayoutHelper.GetLayoutScale(this);
        var maximumWidth = double.IsFinite(availableSize.Width) ? MathUtils.DipToPx(availableSize.Width, scale) : int.MaxValue;
        var maximumHeight = double.IsFinite(availableSize.Height) ? MathUtils.DipToPx(availableSize.Height, scale) : int.MaxValue;
        var minimumWidth = Math.Min(maximumWidth, MathUtils.DipToPx(!double.IsNaN(Width) ? availableSize.Width : Math.Max(ItemMinWidth, MinimumSize.Width), scale));
        var minimumHeight = Math.Min(maximumHeight, MathUtils.DipToPx(!double.IsNaN(Height) ? availableSize.Height : Math.Max(ItemMinHeight, MinimumSize.Height), scale));
        int Px(double value) => MathUtils.DipToPx((float)value, (float)scale);
        var horizontal = Px(HorizontalPadding * 2); var vertical = Px(VerticalPadding * 2);
        var start = HasLabel && IconPosition == NavigationItemIconPosition.Start;
        Children[1].Measure(new Size((start ? maximumWidth : Math.Max(0, maximumWidth - horizontal)) / scale,
            (start ? maximumHeight : Math.Max(0, maximumHeight - vertical)) / scale));
        var iw = MathUtils.DipToPx(Children[1].DesiredSize.Width, scale);
        var ih = MathUtils.DipToPx(Children[1].DesiredSize.Height, scale);
        if (HasLabel)
            Children[2].Measure(new Size((start ? Math.Max(0, maximumWidth - iw - Px(IconLabelSpace)) : maximumWidth) / scale,
                (start ? maximumHeight : Math.Max(0, maximumHeight - Math.Min(ih + vertical, maximumHeight) - Px(TopIndicatorLabelSpacing))) / scale));
        var lw = HasLabel ? MathUtils.DipToPx(Children[2].DesiredSize.Width, scale) : 0;
        var lh = HasLabel ? MathUtils.DipToPx(Children[2].DesiredSize.Height, scale) : 0;
        var totalWidth = start ? iw + lw + Px(IconLabelSpace + HorizontalPadding * 2) : iw + horizontal;
        var totalHeight = (start ? Math.Max(ih, lh) : ih) + vertical;
        var rw = Math.Min(totalWidth, maximumWidth); var rh = Math.Min(totalHeight, maximumHeight);
        var aw = Math.Min(MathUtils.RoundToInt(totalWidth * Math.Max(0, SelectionProgress)), maximumWidth);
        var width = Math.Clamp(HasLabel && !start ? Math.Max(lw, rw) : rw, minimumWidth, maximumWidth);
        var height = Math.Clamp(HasLabel && !start ? MathUtils.RoundToInt(rh + (float)TopIndicatorLabelSpacing * (float)scale + lh + (float)TopItemVerticalPadding * (float)scale * 2) : rh, minimumHeight, maximumHeight);
        _icon = new PixelSize(iw, ih);
        _label = new PixelSize(lw, lh);
        _indicator = new PixelSize(aw, rh);
        _ripple = new PixelSize(rw, rh);
        Children[0].Measure(new Size(aw / scale, rh / scale));
        Children[3].Measure(new Size(rw / scale, rh / scale));
        return new Size(width / scale, height / scale);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // NavigationItem.kt centers in the allocated item. Centering in the
        // natural width first loses a pixel when the indicator overshoots it.
        var scale = LayoutHelper.GetLayoutScale(this);
        var width = MathUtils.DipToPx(finalSize.Width, scale);
        var height = MathUtils.DipToPx(finalSize.Height, scale);
        int Px(double value) => MathUtils.DipToPx((float)value, (float)scale);
        void Place(Control child, PixelSize box, int x, int y) =>
            child.Arrange(new Rect(x / scale, y / scale, box.Width / scale, box.Height / scale));

        var top = HasLabel && IconPosition == NavigationItemIconPosition.Top;
        var start = HasLabel && !top;
        var iconY = top ? Px(TopItemVerticalPadding + VerticalPadding) : (height - _icon.Height) / 2;
        var indicatorY = top ? iconY - Px(VerticalPadding) : (height - _indicator.Height) / 2;
        var labelOffset = _icon.Width + Px(IconLabelSpace);
        var iconX = (width - (start ? labelOffset + _label.Width : _icon.Width)) / 2;
        // A Start icon's badge can extend over the label.
        Children[1].ZIndex = start ? 1 : 0;
        Children[3].ZIndex = 2;
        Place(Children[0], _indicator, (width - _indicator.Width) / 2, indicatorY);
        Place(Children[1], _icon, iconX, iconY);
        if (HasLabel)
        {
            var labelX = start ? iconX + labelOffset : (width - _label.Width) / 2;
            var labelY = top ? iconY + _icon.Height + Px(VerticalPadding + TopIndicatorLabelSpacing)
                : (height - _label.Height) / 2;
            Place(Children[2], _label, labelX, labelY);
        }
        Place(Children[3], _ripple, (width - _ripple.Width) / 2, indicatorY);
        if (Children[0] is Border indicator)
            indicator.CornerRadius = double.IsPositiveInfinity(IndicatorShape.TopLeft) ? new CornerRadius(Math.Min(_indicator.Width, _indicator.Height) / scale / 2) : IndicatorShape;
        if (Children[3] is MaterialSurface ripple)
            ripple.CornerRadius = double.IsPositiveInfinity(IndicatorShape.TopLeft) ? new CornerRadius(Math.Min(_ripple.Width, _ripple.Height) / scale / 2) : IndicatorShape;
        return finalSize;
    }
}
