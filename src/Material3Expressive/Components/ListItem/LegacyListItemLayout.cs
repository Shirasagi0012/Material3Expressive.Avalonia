// ListItemMeasurePolicy for the baseline overload, AndroidX 919e948eaa35. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media.TextFormatting.Unicode;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

internal sealed class LegacyListItemLayout : Panel
{
    public static readonly StyledProperty<double> OneLineHeightProperty = ListItem.OneLineHeightProperty.AddOwner<LegacyListItemLayout>();
    public static readonly StyledProperty<double> TwoLineHeightProperty = ListItem.TwoLineHeightProperty.AddOwner<LegacyListItemLayout>();
    public static readonly StyledProperty<double> ThreeLineHeightProperty = ListItem.ThreeLineHeightProperty.AddOwner<LegacyListItemLayout>();
    public static readonly StyledProperty<double> HorizontalPaddingProperty = AvaloniaProperty.Register<LegacyListItemLayout, double>(nameof(HorizontalPadding));
    public static readonly StyledProperty<double> VerticalPaddingProperty = AvaloniaProperty.Register<LegacyListItemLayout, double>(nameof(VerticalPadding));
    public static readonly StyledProperty<double> ThreeLineVerticalPaddingProperty = AvaloniaProperty.Register<LegacyListItemLayout, double>(nameof(ThreeLineVerticalPadding));
    public static readonly StyledProperty<double> FontScaleProperty = AvaloniaProperty.Register<LegacyListItemLayout, double>(nameof(FontScale), 1);
    public double OneLineHeight { get => GetValue(OneLineHeightProperty); set => SetValue(OneLineHeightProperty, value); }
    public double TwoLineHeight { get => GetValue(TwoLineHeightProperty); set => SetValue(TwoLineHeightProperty, value); }
    public double ThreeLineHeight { get => GetValue(ThreeLineHeightProperty); set => SetValue(ThreeLineHeightProperty, value); }
    public double HorizontalPadding { get => GetValue(HorizontalPaddingProperty); set => SetValue(HorizontalPaddingProperty, value); }
    public double VerticalPadding { get => GetValue(VerticalPaddingProperty); set => SetValue(VerticalPaddingProperty, value); }
    public double ThreeLineVerticalPadding { get => GetValue(ThreeLineVerticalPaddingProperty); set => SetValue(ThreeLineVerticalPaddingProperty, value); }
    public double FontScale { get => GetValue(FontScaleProperty); set => SetValue(FontScaleProperty, value); }

    static LegacyListItemLayout() => AffectsMeasure<LegacyListItemLayout>(OneLineHeightProperty, TwoLineHeightProperty, ThreeLineHeightProperty,
        HorizontalPaddingProperty, VerticalPaddingProperty, ThreeLineVerticalPaddingProperty, FontScaleProperty);

    private ContentPresenter Leading => (ContentPresenter)Children[0];
    private ContentPresenter Trailing => (ContentPresenter)Children[1];
    private ContentPresenter Overline => (ContentPresenter)Children[2];
    private ContentPresenter Headline => (ContentPresenter)Children[3];
    private ContentPresenter Supporting => (ContentPresenter)Children[4];
    private bool _threeLine;

    protected override Size MeasureOverride(Size available)
    {
        var scale = LayoutHelper.GetLayoutScale(this);
        double Round(double dip) => double.IsFinite(dip) ? MathUtils.DipToPx(dip, scale) / scale : dip;
        foreach (var slot in Children.Cast<ContentPresenter>())
        {
            slot.IsVisible = slot.Content is not null || slot.ContentTemplate is not null;
            slot.UpdateChild();
        }

        var horizontalPadding = Round(HorizontalPadding * 2);
        var innerWidth = Math.Max(0, Round(available.Width) - horizontalPadding);
        var height = Round(available.Height);
        double MinSideWidth(ContentPresenter slot)
        {
            if (!slot.IsVisible) return 0;
            slot.Measure(new Size(double.PositiveInfinity, height));
            // The default intrinsic pass measures loosely. A text paragraph supplies its
            // own minimum intrinsic width (longest unbreakable segment) instead.
            if (slot.Child is not TextBlock { Text: { Length: > 0 } value } text || double.IsFinite(text.Width))
                return slot.DesiredSize.Width;
            var breaks = new LineBreakEnumerator(value.AsSpan());
            var width = 0d;
            var start = 0;
            while (breaks.MoveNext(out var lineBreak))
            {
                var length = lineBreak.PositionMeasure - start;
                if (length > 0)
                    width = Math.Max(width, text.TextLayout.HitTestTextRange(start, length).Sum(rect => rect.Width));
                start = lineBreak.PositionWrap;
            }
            var inset = text.Padding.Left + text.Padding.Right;
            return slot.Padding.Left + slot.Padding.Right + text.Margin.Left + text.Margin.Right
                + Math.Min(text.MaxWidth, Math.Max(text.MinWidth, Math.Ceiling(width * scale) / scale + inset));
        }
        var supportingWidth = Math.Max(0, innerWidth - MinSideWidth(Leading) - MinSideWidth(Trailing));
        Supporting.Measure(new Size(supportingWidth, double.PositiveInfinity));
        var estimatedThreeLine = Overline.IsVisible && Supporting.IsVisible || Supporting.DesiredSize.Height > Round(30 * FontScale);
        var innerHeight = Math.Max(0, height - Round((estimatedThreeLine ? ThreeLineVerticalPadding : VerticalPadding) * 2));
        Leading.Measure(new Size(innerWidth, innerHeight));
        Trailing.Measure(new Size(Math.Max(0, innerWidth - Leading.DesiredSize.Width), innerHeight));
        var sidesWidth = Leading.DesiredSize.Width + Trailing.DesiredSize.Width;
        var bodyWidth = Math.Max(0, innerWidth - sidesWidth);
        Headline.Measure(new Size(bodyWidth, innerHeight));
        Supporting.Measure(new Size(bodyWidth, Math.Max(0, innerHeight - Headline.DesiredSize.Height)));
        Overline.Measure(new Size(bodyWidth, Math.Max(0, innerHeight - Headline.DesiredSize.Height - Supporting.DesiredSize.Height)));

        var (first, last) = MaterialTextBaseline.Read(Supporting, scale);
        _threeLine = Supporting.IsVisible && (Overline.IsVisible || first != last);
        var minimum = _threeLine ? ThreeLineHeight : Supporting.IsVisible || Overline.IsVisible ? TwoLineHeight : OneLineHeight;
        var bodyHeight = Overline.DesiredSize.Height + Headline.DesiredSize.Height + Supporting.DesiredSize.Height;
        var contentHeight = Math.Max(bodyHeight, Math.Max(Leading.DesiredSize.Height, Trailing.DesiredSize.Height));
        var width = double.IsFinite(innerWidth) ? Round(available.Width) : horizontalPadding + sidesWidth
            + Math.Max(Headline.DesiredSize.Width, Math.Max(Overline.DesiredSize.Width, Supporting.DesiredSize.Width));
        var verticalPadding = Round((_threeLine ? ThreeLineVerticalPadding : VerticalPadding) * 2);
        return new Size(width, Math.Min(height, Math.Max(Round(minimum), contentHeight + verticalPadding)));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var scale = LayoutHelper.GetLayoutScale(this);
        var inset = MathUtils.DipToPx(HorizontalPadding, scale) / scale;
        double Y(double height) => _threeLine ? MathUtils.DipToPx(ThreeLineVerticalPadding, scale) / scale
            : MathUtils.DipToPx((final.Height - height) / 2, scale) / scale;
        void Place(ContentPresenter slot, double x, double y) => slot.Arrange(new Rect(new Point(x, y), slot.DesiredSize));
        Place(Leading, inset, Y(Leading.DesiredSize.Height));
        Place(Trailing, final.Width - inset - Trailing.DesiredSize.Width, Y(Trailing.DesiredSize.Height));
        var bodyX = inset + Leading.DesiredSize.Width;
        var bodyY = Y(Overline.DesiredSize.Height + Headline.DesiredSize.Height + Supporting.DesiredSize.Height);
        Place(Overline, bodyX, bodyY);
        Place(Headline, bodyX, bodyY + Overline.DesiredSize.Height);
        Place(Supporting, bodyX, bodyY + Overline.DesiredSize.Height + Headline.DesiredSize.Height);
        return final;
    }
}
