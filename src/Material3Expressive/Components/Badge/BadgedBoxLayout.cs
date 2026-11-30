using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

// Internal analogue of Badge.kt's badgeBounds() ruler provider. Only the upstream
// navigation item layouts provide these bounds; it does not clip or change measure.
internal sealed class BadgeBounds : AvaloniaObject
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<BadgeBounds, Control, bool>("IsEnabled");
    public static bool GetIsEnabled(Control control) => control.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(Control control, bool value) => control.SetValue(IsEnabledProperty, value);
}

internal sealed class BadgedBoxLayout : Panel
{
    public static readonly StyledProperty<double> SmallHorizontalOffsetProperty = AvaloniaProperty.Register<BadgedBoxLayout, double>(nameof(SmallHorizontalOffset));
    public static readonly StyledProperty<double> SmallVerticalOffsetProperty = AvaloniaProperty.Register<BadgedBoxLayout, double>(nameof(SmallVerticalOffset));
    public static readonly StyledProperty<double> LargeHorizontalOffsetProperty = AvaloniaProperty.Register<BadgedBoxLayout, double>(nameof(LargeHorizontalOffset));
    public static readonly StyledProperty<double> LargeVerticalOffsetProperty = AvaloniaProperty.Register<BadgedBoxLayout, double>(nameof(LargeVerticalOffset));

    public double SmallHorizontalOffset { get => GetValue(SmallHorizontalOffsetProperty); set => SetValue(SmallHorizontalOffsetProperty, value); }
    public double SmallVerticalOffset { get => GetValue(SmallVerticalOffsetProperty); set => SetValue(SmallVerticalOffsetProperty, value); }
    public double LargeHorizontalOffset { get => GetValue(LargeHorizontalOffsetProperty); set => SetValue(LargeHorizontalOffsetProperty, value); }
    public double LargeVerticalOffset { get => GetValue(LargeVerticalOffsetProperty); set => SetValue(LargeVerticalOffsetProperty, value); }

    static BadgedBoxLayout()
    {
        AffectsArrange<BadgedBoxLayout>(SmallHorizontalOffsetProperty, SmallVerticalOffsetProperty, LargeHorizontalOffsetProperty, LargeVerticalOffsetProperty);
    }

    private double _end = double.PositiveInfinity;
    private double _top = double.NegativeInfinity;
    private Size _badgeSize;

    internal (int First, int Last) ReadAnchorBaselines(double scale, double top)
    {
        // Badge.kt publishes only the anchor's alignment lines.
        var anchor = Children[0];
        if (anchor is not ContentPresenter { Child: { } child } presenter)
            return MaterialTextBaseline.ReadAt(anchor, scale, top + anchor.Margin.Top);

        double childTop;
        if (IsArrangeValid && presenter.IsArrangeValid && child.IsArrangeValid)
            childTop = presenter.Bounds.Y + child.Bounds.Y;
        else
        {
            // A consumer can ask during measure. Follow the template's centered ContentPresenter
            // without arranging application content or consulting last frame's bounds.
            var available = DesiredSize;
            var slot = presenter.DesiredSize.Constrain(available);
            if (presenter.UseLayoutRounding)
            {
                available = LayoutHelper.RoundLayoutSizeUp(available, scale);
                slot = LayoutHelper.RoundLayoutSizeUp(slot, scale);
            }
            var origin = new Point(0, (available.Height - slot.Height) / 2);
            if (presenter.UseLayoutRounding) origin = LayoutHelper.RoundLayoutPoint(origin, scale);

            // Layoutable.ArrangeCore adds the child's raw margin to the slot origin and
            // rounds their sum. At fractional density the two roundings are observable.
            var position = origin.WithY(origin.Y + child.Margin.Top);
            childTop = child.UseLayoutRounding ? LayoutHelper.RoundLayoutPoint(position, scale).Y : position.Y;
        }
        return MaterialTextBaseline.ReadAt(presenter, scale, top, top + childTop);
    }

    public BadgedBoxLayout() => LayoutUpdated += (_, _) =>
    {
        // Avalonia assigns each ancestor's Bounds after ArrangeOverride. Resolve
        // rulers when the layout pass has completed, then re-arrange only on change.
        var bounds = this.GetVisualAncestors().OfType<Control>().FirstOrDefault(BadgeBounds.GetIsEnabled);
        var end = double.PositiveInfinity;
        var top = double.NegativeInfinity;
        if (bounds is not null && TopLevel.GetTopLevel(this) is { } root)
        {
            var origin = bounds.TranslatePoint(default, root)!.Value;
            var endPoint = bounds.TranslatePoint(new Point(bounds.Bounds.Width, 0), root)!.Value;
            var localOrigin = this.TranslatePoint(default, root)!.Value;
            var localEnd = this.TranslatePoint(new Point(Bounds.Width, 0), root)!.Value;
            // badgeBounds provides a physical ruler (not providesRelative). Compose
            // reads physical coordinates *before* placeRelative's RTL conversion.
            // Undo Avalonia's mirrored local space when reading that same ruler.
            end = Math.Max(origin.X, endPoint.X) - Math.Min(localOrigin.X, localEnd.X);
            top = origin.Y - localOrigin.Y;
        }
        if (end == _end && top == _top) return;
        _end = end;
        _top = top;
        InvalidateArrange();
    };

    protected override Size MeasureOverride(Size availableSize)
    {
        // Measure the badge first; its height never inherits the owner's minimum.
        Children[1].Measure(availableSize);
        var minimumWidth = double.IsNaN(Width) ? MinWidth : availableSize.Width;
        _badgeSize = new Size(Math.Max(Children[1].DesiredSize.Width, Math.Min(minimumWidth, availableSize.Width)), Children[1].DesiredSize.Height);
        Children[0].Measure(availableSize);
        return Children[0].DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var scale = LayoutHelper.GetLayoutScale(this);
        var width = MathUtils.DipToPx(finalSize.Width, scale);
        var badge = Children[1];
        var badgeWidth = MathUtils.DipToPx(_badgeSize.Width, scale);
        var badgeHeight = MathUtils.DipToPx(_badgeSize.Height, scale);
        // Keep the existing width classification independent of configurable size/offset tokens.
        var hasContent = badgeWidth > MathUtils.DipToPx(6, scale);
        // No explicit RTL flip: Avalonia mirrors this panel's local coordinates,
        // the equivalent of Compose placeRelative, without mirroring text glyphs.
        var x = width - MathUtils.DipToPx(hasContent ? LargeHorizontalOffset : SmallHorizontalOffset, scale);
        if (double.IsFinite(_end)) x = Math.Min(x, (int)(_end * scale) - badgeWidth);
        var y = -badgeHeight + MathUtils.DipToPx(hasContent ? LargeVerticalOffset : SmallVerticalOffset, scale);
        if (double.IsFinite(_top)) y = Math.Max(y, (int)(_top * scale));
        Children[0].Arrange(new Rect(finalSize));
        badge.Arrange(new Rect(x / scale, y / scale, badgeWidth / scale, badgeHeight / scale));
        return finalSize;
    }
}
