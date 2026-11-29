// Fixed ThreePaneScaffold.kt / ThreePaneContentMeasurePolicy. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Components;

/// <summary>Three Material pane slots sharing one partition and placement policy.</summary>
public abstract partial class ThreePaneScaffold : Control
{
    public static readonly StyledProperty<PaneScaffoldDirective> DirectiveProperty =
        AvaloniaProperty.Register<ThreePaneScaffold, PaneScaffoldDirective>(nameof(Directive), PaneScaffoldDirective.Default);
    public PaneScaffoldDirective Directive { get => GetValue(DirectiveProperty); set => SetValue(DirectiveProperty, value); }

    public static readonly StyledProperty<ThreePaneScaffoldValue?> ValueProperty =
        AvaloniaProperty.Register<ThreePaneScaffold, ThreePaneScaffoldValue?>(nameof(Value));
    public ThreePaneScaffoldValue? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    public static readonly StyledProperty<PaneExpansionState?> PaneExpansionStateProperty =
        AvaloniaProperty.Register<ThreePaneScaffold, PaneExpansionState?>(nameof(PaneExpansionState));
    public PaneExpansionState? PaneExpansionState { get => GetValue(PaneExpansionStateProperty); set => SetValue(PaneExpansionStateProperty, value); }

    public static readonly StyledProperty<Control?> PaneExpansionDragHandleProperty =
        AvaloniaProperty.Register<ThreePaneScaffold, Control?>(nameof(PaneExpansionDragHandle));
    public Control? PaneExpansionDragHandle { get => GetValue(PaneExpansionDragHandleProperty); set => SetValue(PaneExpansionDragHandleProperty, value); }

    public static readonly StyledProperty<Control?> ExtraPaneProperty =
        AvaloniaProperty.Register<ThreePaneScaffold, Control?>(nameof(ExtraPane));
    public Control? ExtraPane { get => GetValue(ExtraPaneProperty); set => SetValue(ExtraPaneProperty, value); }

    public static readonly AttachedProperty<double> PreferredWidthProperty =
        AvaloniaProperty.RegisterAttached<ThreePaneScaffold, Control, double>("PreferredWidth", double.NaN, validate: ValidLength);
    public static readonly AttachedProperty<double> PreferredHeightProperty =
        AvaloniaProperty.RegisterAttached<ThreePaneScaffold, Control, double>("PreferredHeight", double.NaN, validate: ValidLength);
    public static readonly AttachedProperty<double> PreferredWidthProportionProperty =
        AvaloniaProperty.RegisterAttached<ThreePaneScaffold, Control, double>("PreferredWidthProportion", double.NaN, validate: ValidFraction);
    public static readonly AttachedProperty<double> PreferredHeightProportionProperty =
        AvaloniaProperty.RegisterAttached<ThreePaneScaffold, Control, double>("PreferredHeightProportion", double.NaN, validate: ValidFraction);
    public static readonly AttachedProperty<Thickness> PaneMarginsProperty =
        AvaloniaProperty.RegisterAttached<ThreePaneScaffold, Control, Thickness>("PaneMargins");

    public static double GetPreferredWidth(Control pane) => pane.GetValue(PreferredWidthProperty);
    public static void SetPreferredWidth(Control pane, double value) => pane.SetValue(PreferredWidthProperty, value);
    public static double GetPreferredHeight(Control pane) => pane.GetValue(PreferredHeightProperty);
    public static void SetPreferredHeight(Control pane, double value) => pane.SetValue(PreferredHeightProperty, value);
    public static double GetPreferredWidthProportion(Control pane) => pane.GetValue(PreferredWidthProportionProperty);
    public static void SetPreferredWidthProportion(Control pane, double value) => pane.SetValue(PreferredWidthProportionProperty, value);
    public static double GetPreferredHeightProportion(Control pane) => pane.GetValue(PreferredHeightProportionProperty);
    public static void SetPreferredHeightProportion(Control pane, double value) => pane.SetValue(PreferredHeightProportionProperty, value);
    public static Thickness GetPaneMargins(Control pane) => pane.GetValue(PaneMarginsProperty);
    public static void SetPaneMargins(Control pane, Thickness value) => pane.SetValue(PaneMarginsProperty, value);

    private static bool ValidLength(double value) => double.IsNaN(value) || (double.IsFinite(value) && value > 0);
    private static bool ValidFraction(double value) => double.IsNaN(value) || value is >= 0 and <= 1;

    private readonly Decorator[] _panes = [new(), new(), new()];
    private readonly Decorator _scrim = new() { ZIndex = 1 };
    private readonly Decorator _handle = new() { ZIndex = 1 };
    private readonly PaneExpansionState _defaultExpansion = new();
    internal PaneExpansionState Expansion => PaneExpansionState ?? _defaultExpansion;
    private double _windowLeft;

    private readonly PaneLayer _layer = new();
    // The scaffold measures the individual slots. A common graphics layer scales the complete
    // group around its center without taking ownership of the caller's RenderTransform.
    private sealed class PaneLayer : Panel
    {
        protected override Size MeasureOverride(Size availableSize) => availableSize;
        protected override Size ArrangeOverride(Size finalSize) => finalSize;
    }

    protected ThreePaneScaffold()
    {
        LogicalChildren.Add(_layer);
        VisualChildren.Add(_layer);
        foreach (var slot in _panes.Append(_handle).Append(_scrim)) _layer.Children.Add(slot);
        LayoutUpdated += (_, _) =>
        {
            if (Directive.ExcludedBounds.Count != 0 && WindowLeft() != _windowLeft) InvalidateArrange();
        };
    }

    protected abstract IReadOnlyList<Role> PaneOrder { get; }
    protected abstract ThreePaneAdaptStrategies DefaultStrategies { get; }
    internal ThreePaneScaffoldValue LayoutValue => ScaffoldState?.TargetState ?? Value ?? ThreePaneScaffoldValue.Calculate(Directive, DefaultStrategies);

    protected void SetPane(Role role, Control? pane)
    {
        var slot = _panes[(int)role];
        if (slot.Child is { } previous) previous.PropertyChanged -= PaneChanged;
        slot.Child = pane;
        if (pane is not null) pane.PropertyChanged += PaneChanged;
        InvalidateArrange();
    }

    private void PaneChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == PreferredWidthProperty || e.Property == PreferredHeightProperty ||
            e.Property == PreferredWidthProportionProperty || e.Property == PreferredHeightProportionProperty ||
            e.Property == PaneMarginsProperty) InvalidateArrange();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ScaffoldStateProperty)
        {
            if (this.IsAttachedToVisualTree()) ConnectScaffoldState(ScaffoldState);
            InvalidateArrange();
        }
        if (change.Property == PaneExpansionStateProperty)
        {
            (PaneExpansionDragHandle as PaneExpansionDragHandle)?.CancelPointer();
            (change.GetOldValue<PaneExpansionState?>() ?? _defaultExpansion).Detach(this);
            InvalidateArrange();
        }
        if (change.Property == PaneExpansionDragHandleProperty)
        {
            if (_handle.Child is PaneExpansionDragHandle previous) previous.Owner = null;
            _handle.Child = PaneExpansionDragHandle;
            if (_handle.Child is PaneExpansionDragHandle handle) handle.Owner = this;
            InvalidateArrange();
        }
        if (change.Property == ExtraPaneProperty) SetPane(Role.Tertiary, ExtraPane);
        if (change.Property == DirectiveProperty || change.Property == ValueProperty || change.Property == FlowDirectionProperty)
            InvalidateArrange();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ConnectScaffoldState(null);
        Expansion.Detach(this);
        base.OnDetachedFromVisualTree(e);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (!double.IsFinite(availableSize.Width) || !double.IsFinite(availableSize.Height))
            throw new InvalidOperationException("A pane scaffold requires a finite available width and height.");
        _layer.Measure(availableSize);
        return availableSize;
    }

    private double WindowLeft()
    {
        if (TopLevel.GetTopLevel(this) is not { } window) return 0;
        var start = this.TranslatePoint(default, window);
        var end = this.TranslatePoint(new Point(Bounds.Width, 0), window);
        return Math.Min(start?.X ?? 0, end?.X ?? 0);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _layer.Arrange(new Rect(finalSize));
        var scale = (float)LayoutHelper.GetLayoutScale(this);
        int Px(double value) => MathUtils.DipToPx((float)value, scale);
        var width = Px(finalSize.Width);
        var height = Px(finalSize.Height);
        var columnGap = Px(Directive.HorizontalPartitionSpacerSize);
        var rowGap = Px(Directive.VerticalPartitionSpacerSize);
        var rtl = FlowDirection == FlowDirection.RightToLeft;
        var value = LayoutValue;
        var order = rtl ? PaneOrder.Reverse() : PaneOrder;
        var present = order.Where(role => _panes[(int)role].Child is not null).ToArray();
        var expanded = present.Where(role => value[role] == PaneAdaptedValue.Expanded).ToArray();
        var reflow = present.Where(role => value[role] is PaneAdaptedValue.Reflowed).Cast<Role?>().FirstOrDefault();
        var placements = new PixelRect?[3];
        _windowLeft = WindowLeft();

        int Preferred(Role role, bool horizontal)
        {
            var child = _panes[(int)role].Child!;
            var length = horizontal ? GetPreferredWidth(child) : GetPreferredHeight(child);
            if (!double.IsNaN(length)) return Px(length);
            var proportion = horizontal ? GetPreferredWidthProportion(child) : GetPreferredHeightProportion(child);
            if (!double.IsNaN(proportion)) return (int)((horizontal ? width : height) * (float)proportion);
            return Px(horizontal ? Directive.DefaultPanePreferredWidth : Directive.DefaultPanePreferredHeight);
        }

        void PlaceColumn(Role pane, int left, int right)
        {
            var bottom = height;
            if (reflow is { } below)
            {
                if (((PaneAdaptedValue.Reflowed)value[below]).Under == pane)
                {
                    var available = height - rowGap;
                    bottom = Math.Max(available - Preferred(below, false), available / 2);
                }
                placements[(int)below] = new PixelRect(left, bottom + rowGap, Math.Max(0, right - left), Math.Max(0, height - bottom - rowGap));
            }
            placements[(int)pane] = new PixelRect(left, 0, Math.Max(0, right - left), Math.Max(0, bottom));
        }

        void PlacePartition(Role[] panes, int left, int right)
        {
            if (panes.Length == 0) return;
            var available = right - left - (panes.Length - 1) * columnGap;
            var widths = panes.Select(role => Preferred(role, true)).ToArray();
            var total = widths.Sum();
            if (available > total)
                widths[Array.IndexOf(panes, panes.Min())] += available - total;
            else if (available < total)
            {
                var ratio = total == 0 ? 0f : (float)available / total;
                for (var i = 0; i < widths.Length; i++) widths[i] = (int)(widths[i] * ratio);
            }
            for (var i = 0; i < panes.Length; i++)
            {
                PlaceColumn(panes[i], left, left + widths[i]);
                left += widths[i] + columnGap;
            }
        }

        var expansion = Expansion;
        expansion.OnMeasured(this, width, scale, rtl);
        if (!expansion.IsUnspecified && expanded.Length == 2)
        {
            var offset = expansion.DraggingOffset;
            var halfGap = columnGap / 2;
            if (offset != PaneExpansionState.Unspecified)
            {
                if (offset <= halfGap) PlaceColumn(expanded[1], expansion.IsDraggingOrSettling ? offset * 2 : 0, width);
                else if (offset >= width - halfGap) PlaceColumn(expanded[0], 0, expansion.IsDraggingOrSettling ? offset * 2 - width : width);
                else
                {
                    PlaceColumn(expanded[0], 0, offset - halfGap);
                    PlaceColumn(expanded[1], offset + halfGap, width);
                }
            }
            else if (expansion.FirstPaneWidth == 0 || expansion.FirstPaneProportion == 0) PlaceColumn(expanded[1], 0, width);
            else if (expansion.FirstPaneWidth >= width - columnGap || expansion.FirstPaneProportion >= 1) PlaceColumn(expanded[0], 0, width);
            else
            {
                var split = expansion.FirstPaneWidth != PaneExpansionState.Unspecified ? expansion.FirstPaneWidth :
                    (int)(expansion.FirstPaneProportion * (width - columnGap));
                PlaceColumn(expanded[0], 0, split);
                PlaceColumn(expanded[1], split + columnGap, width);
            }
        }
        else if (Directive.ExcludedBounds.Count == 0) PlacePartition(expanded, 0, width);
        else
        {
            var partitions = new List<(int Left, int Right)>();
            var left = 0;
            var right = width;
            foreach (var hinge in Directive.ExcludedBounds)
            {
                var hingeLeft = Px(hinge.X - _windowLeft);
                var hingeRight = Px(hinge.Right - _windowLeft);
                if (hingeLeft <= left) left = Math.Max(left, hingeRight);
                else if (hingeRight >= right) right = Math.Min(right, hingeLeft);
                else
                {
                    partitions.Add((left, hingeLeft));
                    left = Math.Max(hingeRight, hingeLeft + columnGap);
                }
            }
            if (left < right) partitions.Add((left, right));
            if (partitions.Count == 1) PlacePartition(expanded, partitions[0].Left, partitions[0].Right);
            else if (partitions.Count == 2 && expanded.Length == 3)
            {
                var (first, second) = (partitions[0], partitions[1]);
                var split = first.Right - first.Left > second.Right - second.Left ? 2 : 1;
                PlacePartition(expanded[..split], first.Left, first.Right);
                PlacePartition(expanded[split..], second.Left, second.Right);
            }
            else
            {
                for (var i = 0; i < Math.Min(partitions.Count, expanded.Length); i++)
                    PlaceColumn(expanded[i], partitions[i].Left, partitions[i].Right);
            }
        }

        var handleOffset = PaneExpansionState.Unspecified;
        if (expanded.Length == 2 && _handle.Child is not null)
        {
            var first = placements[(int)expanded[0]];
            var second = placements[(int)expanded[1]];
            handleOffset = expansion.IsDraggingOrSettling && expansion.DraggingOffset != PaneExpansionState.Unspecified ? expansion.DraggingOffset :
                first is { } a ? second is { } b ? (a.Right + b.X) / 2 : a.Right : second.HasValue ? 0 : PaneExpansionState.Unspecified;
        }
        expansion.MeasuredOffset = handleOffset;
        if (handleOffset == PaneExpansionState.Unspecified && _handle.Child is PaneExpansionDragHandle inactive) inactive.CancelPointer();
        _handle.IsVisible = handleOffset != PaneExpansionState.Unspecified;
        if (_handle.IsVisible)
        {
            var margin = Math.Min(columnGap / 2, width / 2);
            var center = Math.Clamp(handleOffset, margin, width - margin);
            _handle.Measure(new Size(double.PositiveInfinity, finalSize.Height));
            var w = Px(_handle.DesiredSize.Width);
            if (_handle.Child is PaneExpansionDragHandle interactive)
            {
                var min = Px(interactive.MinTouchTargetSize);
                var appliedMargin = Math.Min(center, width - center);
                w = Math.Max(w, appliedMargin < min / 2 ? 2 * (min - appliedMargin) : min);
            }
            var h = Px(_handle.DesiredSize.Height);
            var x = center - w / 2;
            _handle.Arrange(new Rect((rtl ? width - x - w : x) / (double)scale,
                (MathUtils.RoundToInt(height / 2f) - h / 2) / (double)scale, w / (double)scale, h / (double)scale));
        }

        foreach (var pane in present)
        {
            if (value[pane] is not PaneAdaptedValue.Levitated floating) continue;
            var w = Math.Min(Preferred(pane, true), width);
            var h = Math.Min(Preferred(pane, false), height);
            var alignment = floating.Alignment.Point;
            var x = MathUtils.RoundToInt((width - w) * (float)(rtl ? 1 - alignment.X : alignment.X));
            var y = MathUtils.RoundToInt((height - h) * (float)alignment.Y);
            placements[(int)pane] = new PixelRect(x, y, w, h);
        }

        // The default scrim slot for plain (non-AnimatedPane) content inspects the primary value first
        // and returns from the slot after that visit, including when its scrim is null.
        _scrim.Child = (value.Primary as PaneAdaptedValue.Levitated)?.Scrim;
        _scrim.IsVisible = _scrim.Child is not null;
        if (_scrim.IsVisible)
        {
            _scrim.Measure(finalSize);
            _scrim.Arrange(new Rect(finalSize));
        }

        for (var i = 0; i < _panes.Length; i++)
        {
            var slot = _panes[i];
            slot.IsVisible = placements[i].HasValue;
            if (placements[i] is not { } rect) continue;
            var margins = GetPaneMargins(slot.Child!);
            var left = Math.Max(rect.X, Px(rtl ? margins.Right : margins.Left));
            var right = Math.Min(rect.Right, width - Px(rtl ? margins.Left : margins.Right));
            var top = Math.Max(rect.Y, Px(margins.Top));
            var bottom = Math.Min(rect.Bottom, height - Px(margins.Bottom));
            var bounds = new Rect((rtl ? width - right : left) / (double)scale, top / (double)scale,
                Math.Max(0, right - left) / (double)scale, Math.Max(0, bottom - top) / (double)scale);
            slot.ZIndex = value[(Role)i] is PaneAdaptedValue.Levitated ? 2 : 0;
            slot.Measure(bounds.Size);
            slot.Arrange(bounds);
        }
        return finalSize;
    }
}
