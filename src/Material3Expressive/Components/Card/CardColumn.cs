using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

/// <summary>
/// Card.kt's default Column: top-to-bottom placement, start alignment and no spacing.
/// Unweighted children consume height first. Weight applies to the direct child, including a CardColumnItem box.
/// </summary>
public sealed class CardColumn : Panel
{
    /// <summary>Size weighted rows from the largest natural height per unit, as in height(IntrinsicSize.Max).</summary>
    public static readonly StyledProperty<bool> UseIntrinsicHeightProperty =
        AvaloniaProperty.Register<CardColumn, bool>(nameof(UseIntrinsicHeight));
    public bool UseIntrinsicHeight
    {
        get => GetValue(UseIntrinsicHeightProperty);
        set => SetValue(UseIntrinsicHeightProperty, value);
    }

    /// <summary>Positive share of the remaining height. NaN means no weight.</summary>
    public static readonly AttachedProperty<double> WeightProperty =
        AvaloniaProperty.RegisterAttached<CardColumn, Control, double>("Weight", double.NaN,
            validate: value => double.IsNaN(value) || (float)value > 0);
    public static double GetWeight(Control child) => child.GetValue(WeightProperty);
    public static void SetWeight(Control child, double value) => child.SetValue(WeightProperty, value);

    /// <summary>Use the full allocation, or let a weighted child choose a smaller height.</summary>
    public static readonly AttachedProperty<bool> FillProperty =
        AvaloniaProperty.RegisterAttached<CardColumn, Control, bool>("Fill", true);
    public static bool GetFill(Control child) => child.GetValue(FillProperty);
    public static void SetFill(Control child, bool value) => child.SetValue(FillProperty, value);

    /// <summary>Logical placement of a direct child, unless it participates in a shared line.</summary>
    public static readonly AttachedProperty<CardColumnAlignment> AlignmentProperty =
        AvaloniaProperty.RegisterAttached<CardColumn, Control, CardColumnAlignment>("Alignment");
    public static CardColumnAlignment GetAlignment(Control child) => child.GetValue(AlignmentProperty);
    public static void SetAlignment(Control child, CardColumnAlignment value) => child.SetValue(AlignmentProperty, value);

    /// <summary>Distance in DIP from the logical start of a child to its shared vertical line.</summary>
    public static readonly AttachedProperty<double> AlignmentLineProperty =
        AvaloniaProperty.RegisterAttached<CardColumn, Control, double>("AlignmentLine", double.NaN,
            validate: value => double.IsNaN(value) || double.IsFinite(value));
    public static double GetAlignmentLine(Control child) => child.GetValue(AlignmentLineProperty);
    public static void SetAlignmentLine(Control child, double value) => child.SetValue(AlignmentLineProperty, value);

    /// <summary>Computes a vertical line from the measured child size. Null means an unspecified line.</summary>
    public static readonly AttachedProperty<Func<Size, double?>?> AlignByProperty =
        AvaloniaProperty.RegisterAttached<CardColumn, Control, Func<Size, double?>?>("AlignBy");
    public static Func<Size, double?>? GetAlignBy(Control child) => child.GetValue(AlignByProperty);
    public static void SetAlignBy(Control child, Func<Size, double?>? value) => child.SetValue(AlignByProperty, value);

    private int _beforeLine;
    private List<Control>? _intrinsicInputs;

    static CardColumn()
    {
        AffectsMeasure<CardColumn>(UseIntrinsicHeightProperty);
        AffectsParentMeasure<CardColumn>(WeightProperty, FillProperty, AlignmentLineProperty, AlignByProperty);
        AffectsParentArrange<CardColumn>(AlignmentProperty);
    }

    // A tight allocation can keep DesiredSize unchanged when the underlying content changes.
    // Observe only the inputs of the last intrinsic pass, until that measurement is invalid.
    private void ObserveIntrinsicInput(Control input)
    {
        (_intrinsicInputs ??= []).Add(input);
        input.PropertyChanged += IntrinsicInputChanged;
    }

    private void IntrinsicInputChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (sender is Control { IsMeasureValid: false } || change.Property == VisualParentProperty)
            InvalidateMeasure();
    }

    protected override void OnMeasureInvalidated()
    {
        base.OnMeasureInvalidated();
        ReleaseIntrinsicInputs();
    }

    private void ReleaseIntrinsicInputs()
    {
        if (_intrinsicInputs is null) return;
        foreach (var input in _intrinsicInputs) input.PropertyChanged -= IntrinsicInputChanged;
        _intrinsicInputs.Clear();
    }

    private static bool TryGetLine(Control child, double scale, out int? line)
    {
        var block = GetAlignBy(child);
        var value = block is null ? GetAlignmentLine(child) : block(child.DesiredSize);
        line = value is double dip && double.IsFinite(dip) ? MathUtils.DipToPx(dip, scale) : null;
        return block is not null || line.HasValue;
    }

    private Size IncludeAlignmentLines(double width, double height)
    {
        var scale = LayoutHelper.GetLayoutScale(this);
        _beforeLine = 0;
        var after = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible || !TryGetLine(child, scale, out var line) || line is null) continue;
            _beforeLine = Math.Max(_beforeLine, line.Value);
            after = Math.Max(after, MathUtils.DipToPx(child.DesiredSize.Width, scale) - line.Value);
        }
        return new Size(Math.Max(width, (_beforeLine + (double)after) / scale), height);
    }

    private static void MeasureItem(Control child, Size available, double minimumHeight = 0)
    {
        ChildConstraints.Apply(child, available, new Size(0, minimumHeight));
        child.Measure(available);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        ReleaseIntrinsicInputs(); // A different incoming size can trigger measure without prior invalidation.
        var weighted = Children.Where(child => child.IsVisible && GetWeight(child) > 0).ToArray();
        if (weighted.Length == 0)
        {
            // Preserve the original direct-child path, including fractional DIP sizes.
            double height = 0, naturalWidth = 0;
            foreach (var child in Children)
            {
                var available = new Size(availableSize.Width, Math.Max(0, availableSize.Height - height));
                MeasureItem(child, available);
                height += child.DesiredSize.Height;
                naturalWidth = Math.Max(naturalWidth, child.DesiredSize.Width);
            }
            return IncludeAlignmentLines(naturalWidth, height);
        }
        var scale = LayoutHelper.GetLayoutScale(this);
        int Px(double value) => double.IsPositiveInfinity(value) ? int.MaxValue : MathUtils.DipToPx(value, scale);
        var maxHeight = Px(availableSize.Height);
        var minHeight = Math.Min(maxHeight, Px(double.IsNaN(Height) ? MinHeight : Math.Max(Height, MinHeight)));
        static float WeightOf(Control child) => (float)Math.Min(GetWeight(child), float.MaxValue);
        var totalWeight = 0f;
        var fixedHeight = 0;
        double width = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible) { child.Measure(default); continue; }
            if (GetWeight(child) > 0)
            {
                totalWeight += WeightOf(child);
                continue;
            }
            var available = new Size(availableSize.Width, maxHeight == int.MaxValue
                ? double.PositiveInfinity : Math.Max(0, maxHeight - fixedHeight) / scale);
            MeasureItem(child, available);
            fixedHeight += Px(child.DesiredSize.Height);
            width = Math.Max(width, child.DesiredSize.Width);
        }
        var intrinsic = UseIntrinsicHeight && minHeight < maxHeight;
        if (intrinsic)
        {
            // RowColumnImpl.intrinsicMainAxisSize. Fixed rows already took their preferred
            // height or exhausted the incoming limit. Round each unit, then the total.
            var requiredUnit = 0;
            foreach (var child in weighted)
            {
                MeasureItem(child, new Size(availableSize.Width, double.PositiveInfinity));
                var perUnit = Px(child.DesiredSize.Height) / WeightOf(child);
                requiredUnit = Math.Max(requiredUnit, MathUtils.RoundToInt(perUnit));
            }
            var required = (long)fixedHeight + MathUtils.RoundToInt(requiredUnit * totalWeight);
            minHeight = maxHeight = (int)Math.Clamp(required, minHeight, maxHeight);
        }
        var weightedHeight = 0;
        // RowColumnMeasurePolicy: Float weights, physical-pixel rounding, then
        // distribute +/- one pixel to the first weighted items to exhaust the remainder.
        var remaining = Math.Max(0, (maxHeight == int.MaxValue ? minHeight : maxHeight) - fixedHeight);
        var unit = remaining / totalWeight;
        var sizes = weighted.Select(item => MathUtils.RoundToInt(unit * WeightOf(item))).ToArray();
        var remainder = remaining - sizes.Sum();
        for (var i = 0; i < weighted.Length; i++)
        {
            var correction = Math.Sign(remainder);
            remainder -= correction;
            var allocation = Math.Max(0, sizes[i] + correction) / scale;
            var item = weighted[i];
            MeasureItem(item, new Size(availableSize.Width, allocation), GetFill(item) ? allocation : 0);
            weightedHeight += Px(item.DesiredSize.Height);
            width = Math.Max(width, item.DesiredSize.Width);
        }
        var result = IncludeAlignmentLines(width, Math.Max(fixedHeight + weightedHeight, minHeight) / scale);
        if (intrinsic && IsMeasureValid)
        {
            foreach (var child in weighted)
            {
                ObserveIntrinsicInput(child);
                if (child is CardColumnItem { Child: { } content }) ObserveIntrinsicInput(content);
            }
        }
        return result;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double y = 0;
        var scale = LayoutHelper.GetLayoutScale(this);
        foreach (var child in Children)
        {
            if (child.IsVisible && TryGetLine(child, scale, out var line))
            {
                // An unspecified line uses physical x=0 in RowColumnImpl, including in RTL.
                var x = line.HasValue ? (_beforeLine - line.Value) / scale :
                    FlowDirection == FlowDirection.RightToLeft ? finalSize.Width - child.DesiredSize.Width : 0;
                child.Arrange(new Rect(x, y, child.DesiredSize.Width, child.DesiredSize.Height));
                y += child.DesiredSize.Height;
                continue;
            }
            if (child is CardColumnItem || child.IsSet(AlignmentProperty))
            {
                var remaining = MathUtils.DipToPx(finalSize.Width - child.DesiredSize.Width, scale);
                var x = GetAlignment(child) switch
                {
                    CardColumnAlignment.Center => (FlowDirection == FlowDirection.RightToLeft
                        ? remaining - MathUtils.RoundToInt(remaining / 2f)
                        : MathUtils.RoundToInt(remaining / 2f)) / scale,
                    CardColumnAlignment.End => remaining / scale,
                    _ => 0
                };
                // Arrange coordinates are logical; Avalonia mirrors the visual tree for RTL.
                child.Arrange(new Rect(x, y, child.DesiredSize.Width, child.DesiredSize.Height));
                y += child.DesiredSize.Height;
                continue;
            }
            // Stretch is Avalonia's default. Here it means Column's default Start; an
            // explicit Center/Right uses the full allocation for ColumnScope.align.
            var width = child.HorizontalAlignment is HorizontalAlignment.Stretch or HorizontalAlignment.Left
                ? child.DesiredSize.Width : finalSize.Width;
            child.Arrange(new Rect(0, y, width, child.DesiredSize.Height));
            y += child.DesiredSize.Height;
        }
        return finalSize;
    }
}
