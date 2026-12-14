using System.Runtime.CompilerServices;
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
        TextBlock.BaselineOffsetProperty.Changed.AddClassHandler<Control>((control, change) =>
        {
            if (change.Priority != Avalonia.Data.BindingPriority.Inherited) InvalidateConsumers(control);
        });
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

    internal static (int First, int Last) ReadAt(Control? control, double scale, double top, double? presenterChildTop = null,
        bool placed = false)
    {
        if (control is not { IsVisible: true }) return (int.MinValue, int.MinValue);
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
            else if (placed)
            {
                if (child.IsVisible && child.IsArrangeValid)
                    result = ReadAt(child, scale, top + child.Bounds.Y, placed: true);
            }
            else
            {
                result = Read(child, scale);
                var y = Px(top + presenter.Padding.Top);
                if (result.First != int.MinValue) result.First += y;
                if (result.Last != int.MinValue) result.Last += y;
            }
        }
        else if (control is Panel or Decorator or UserControl or ContentControl { Presenter: not null })
        {
            result = ReadChildren(control, scale, top);
            if (!placed && control.IsAttachedToVisualTree())
                Observers.GetValue(control, static root => new PlacementObserver(root)).Track(scale, top, result);
        }
        if (last is { } explicitLast) result.Last = Px(top + explicitLast);
        return result;
    }

    // AlignmentLine.kt merges FirstBaseline with min and LastBaseline with max. Use the
    // parent's actual placements, never render transforms or speculative child arrangement.
    private static (int First, int Last) ReadChildren(Control container, double scale, double top)
    {
        // A ContentControl's registered presenter identifies its content without treating
        // decorative labels or other controls in the template as part of the slot.
        if (container is ContentControl { Presenter: { } presenter })
        {
            for (Visual? part = presenter; part != container; part = part.GetVisualParent())
            {
                if (part is not Control { IsVisible: true, IsArrangeValid: true })
                    return (int.MinValue, int.MinValue);
                top += part.Bounds.Y;
            }
            return ReadAt(presenter, scale, top, placed: true);
        }

        var first = int.MinValue;
        var last = int.MinValue;
        foreach (var visual in container.GetVisualChildren())
        {
            if (visual is not Control { IsVisible: true, IsArrangeValid: true } child) continue;
            var lines = ReadAt(child, scale, top + child.Bounds.Y, placed: true);
            if (lines.First != int.MinValue && (first == int.MinValue || lines.First < first)) first = lines.First;
            last = Math.Max(last, lines.Last);
        }
        return (first, last);
    }

    // A custom panel may position its children only in ArrangeOverride, and it may move
    // them without changing DesiredSize. Observe just the queried root of a composite slot.
    private static readonly ConditionalWeakTable<Control, PlacementObserver> Observers = new();

    private sealed class PlacementObserver
    {
        private double _scale, _top;
        private (int First, int Last) _lines;

        internal PlacementObserver(Control root)
        {
            root.LayoutUpdated += Updated;
            root.DetachedFromVisualTree += Detach;
        }

        internal void Track(double scale, double top, (int First, int Last) lines) =>
            (_scale, _top, _lines) = (scale, top, lines);

        private void Updated(object? sender, EventArgs e)
        {
            if (sender is not Control { IsArrangeValid: true, IsEffectivelyVisible: true } root ||
                GetFirst(root) != null || root.IsSet(TextBlock.BaselineOffsetProperty)) return;
            var current = ReadChildren(root, _scale, _top);
            if (current == _lines) return;
            _lines = current;
            foreach (var ancestor in root.GetVisualAncestors().OfType<Control>()) ancestor.InvalidateMeasure();
        }

        private void Detach(object? sender, VisualTreeAttachmentEventArgs e)
        {
            var root = (Control)sender!;
            root.LayoutUpdated -= Updated;
            root.DetachedFromVisualTree -= Detach;
            Observers.Remove(root);
        }
    }
}
