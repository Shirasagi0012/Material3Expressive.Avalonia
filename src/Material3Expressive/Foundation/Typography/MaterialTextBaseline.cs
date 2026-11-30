using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Typography;

// Opt-in for a Material layout that knows which measured child supplies its alignment lines.
// The supplied top is the provider's origin in the consumer's DIP coordinates.
internal interface IMaterialTextBaselineProvider
{
    (int First, int Last) ReadTextBaselines(double scale, double top);
}

/// <summary>Explicit first/last text baselines for custom content consumed by Material layouts.</summary>
/// <remarks>Offsets are DIP from the control's top edge, excluding its margin. They are not
/// inherited. A first baseline without a last baseline describes single-line content.</remarks>
public static class MaterialTextBaseline
{
    public static readonly AttachedProperty<double?> FirstProperty =
        AvaloniaProperty.RegisterAttached<Control, double?>("First", typeof(MaterialTextBaseline),
            validate: value => value is null || double.IsFinite(value.Value));
    public static readonly AttachedProperty<double?> LastProperty =
        AvaloniaProperty.RegisterAttached<Control, double?>("Last", typeof(MaterialTextBaseline),
            validate: value => value is null || double.IsFinite(value.Value));

    public static double? GetFirst(Control control) => control.GetValue(FirstProperty);
    public static void SetFirst(Control control, double? value) => control.SetValue(FirstProperty, value);
    public static double? GetLast(Control control) => control.GetValue(LastProperty);
    public static void SetLast(Control control, double? value) => control.SetValue(LastProperty, value);

    static MaterialTextBaseline()
    {
        FirstProperty.Changed.AddClassHandler<Control>((control, _) => InvalidateConsumers(control));
        LastProperty.Changed.AddClassHandler<Control>((control, _) => InvalidateConsumers(control));
    }

    private static void InvalidateConsumers(Control control)
    {
        // A baseline can change without changing DesiredSize. Invalidate the consuming layout,
        // including intervening presenters, rather than waiting for a size-change notification.
        control.InvalidateMeasure();
        foreach (var ancestor in control.GetVisualAncestors().OfType<Control>()) ancestor.InvalidateMeasure();
    }

    internal static (int First, int Last) Read(Control? control, double scale) =>
        ReadAt(control, scale, control?.Margin.Top ?? 0);

    internal static (int First, int Last) ReadAt(Control? control, double scale, double top, double? presenterChildTop = null)
    {
        if (control is null) return (int.MinValue, int.MinValue);
        int Px(double value) => MathUtils.DipToPx((float)value, (float)scale);
        var first = GetFirst(control);
        var last = GetLast(control);
        // Keep the existing native single-baseline entry usable for custom tooltip content.
        if (first is null && control.IsSet(TextBlock.BaselineOffsetProperty))
            first = TextBlock.GetBaselineOffset(control);
        if (first is { } explicitFirst)
            return (Px(top + explicitFirst), Px(top + (last ?? explicitFirst)));

        var result = (First: int.MinValue, Last: int.MinValue);
        if (control is IMaterialTextBaselineProvider provider)
        {
            result = provider.ReadTextBaselines(scale, top);
        }
        else if (control is TextBlock text && text.TextLayout.TextLines is { Count: > 0 } lines)
        {
            var y = top + text.Padding.Top;
            result = (Px(y + lines[0].Baseline), Px(y + lines.Take(lines.Count - 1).Sum(line => line.Height) + lines[^1].Baseline));
        }
        else if (control is ContentPresenter { Child: { } child } presenter)
        {
            if (presenterChildTop is { } childTop)
                result = ReadAt(child, scale, childTop);
            else
            {
                result = Read(child, scale);
                var y = Px(top + presenter.Padding.Top);
                if (result.First != int.MinValue) result.First += y;
                if (result.Last != int.MinValue) result.Last += y;
            }
        }
        if (last is { } explicitLast) result.Last = Px(top + explicitLast);
        return result;
    }
}
