using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace Material3Expressive.Foundation.Interaction;

// Native CheckBox and RadioButton put optional content beside the padded indicator.
// Their non-interactive displays use SelectionDisplayLayout without this minimum.
internal sealed class SelectionRowLayout : Panel
{
    public SelectionRowLayout() => MaterialInteractiveSize.BindDefault(this);

    public static readonly StyledProperty<double> IndicatorSizeProperty =
        AvaloniaProperty.Register<SelectionRowLayout, double>(nameof(IndicatorSize), 20);
    public double IndicatorSize { get => GetValue(IndicatorSizeProperty); set => SetValue(IndicatorSizeProperty, value); }
    public static readonly StyledProperty<Thickness> IndicatorPaddingProperty =
        AvaloniaProperty.Register<SelectionRowLayout, Thickness>(nameof(IndicatorPadding), new Thickness(2));
    public Thickness IndicatorPadding { get => GetValue(IndicatorPaddingProperty); set => SetValue(IndicatorPaddingProperty, value); }

    static SelectionRowLayout() => AffectsMeasure<SelectionRowLayout>(MaterialInteractiveSize.MinimumProperty, MaterialInteractiveSize.DefaultMinimumProperty,
        IndicatorSizeProperty, IndicatorPaddingProperty);

    private Size IndicatorSlot => new(IndicatorSize + IndicatorPadding.Left + IndicatorPadding.Right,
        IndicatorSize + IndicatorPadding.Top + IndicatorPadding.Bottom);

    private Size MinimumSlot
    {
        get
        {
            var minimum = MaterialInteractiveSize.Resolve(this);
            var indicator = IndicatorSlot;
            return new Size(Math.Max(indicator.Width, minimum), Math.Max(indicator.Height, minimum));
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count != 2) return default;
        Children[0].Measure(IndicatorSlot);
        var minimum = MinimumSlot;
        var owner = (ToggleButton)TemplatedParent!;
        var padding = owner.Content is null ? default : owner.Padding;
        Children[1].Measure(new Size(Math.Max(0, availableSize.Width - minimum.Width - padding.Left - padding.Right),
            availableSize.Height));
        var content = owner.Content is null ? default : Children[1].DesiredSize;
        return new Size(minimum.Width + content.Width + padding.Left + padding.Right,
            Math.Max(minimum.Height, content.Height + padding.Top + padding.Bottom));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count != 2) return finalSize;
        var minimum = MinimumSlot;
        var owner = (ToggleButton)TemplatedParent!;
        var scale = LayoutHelper.GetLayoutScale(this);

        // Round within the unconstrained slot first. The offset caused by a tight
        // parent constraint truncates towards zero in physical pixels.
        double Center(double slot, double child, double required)
        {
            var allocated = Math.Max(slot, required);
            return (MathUtils.RoundToInt((allocated - child) * scale / 2)
                    + Math.Truncate((slot - allocated) * scale / 2)) / scale;
        }

        var contentStart = Math.Min(minimum.Width, finalSize.Width);
        var slotWidth = owner.Content is null ? finalSize.Width : contentStart;
        var indicator = IndicatorSlot;
        Children[0].Arrange(new Rect(Center(slotWidth, indicator.Width, minimum.Width),
            Center(finalSize.Height, indicator.Height, minimum.Height), indicator.Width, indicator.Height));
        var padding = owner.Content is null ? default : owner.Padding;
        Children[1].Arrange(new Rect(contentStart + padding.Left, padding.Top,
            Math.Max(0, finalSize.Width - minimum.Width - padding.Left - padding.Right),
            Math.Max(0, finalSize.Height - padding.Top - padding.Bottom)));
        return finalSize;
    }
}
