/* BottomAppBar layout translated from fixed AndroidX AppBar.kt. Apache License 2.0. */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

internal sealed class AppBarBottomChrome : Decorator
{
    internal BottomAppBar Owner => (BottomAppBar)TemplatedParent!;

    private BottomAppBarState? _state;
    private AppBarDirectDrag? _drag;
    private double _fullHeight;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ObserveState();
        _drag = new AppBarDirectDrag(
            this,
            () => !Owner.TouchExplorationEnabled && Owner.ScrollBehavior is { IsPinned: false } behavior
                ? behavior.State
                : null,
            (velocity, clock, token) => Owner.ScrollBehavior!.SettleAsync(velocity, clock, token),
            deltaSign: -1);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_state is { })
            _state.PropertyChanged -= StateChanged;
        _state = null;
        _drag?.Dispose();
        _drag = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void StateChanged(object? sender, AvaloniaPropertyChangedEventArgs e) => InvalidateMeasure();

    private void ObserveState()
    {
        if (_state is { })
            _state.PropertyChanged -= StateChanged;
        _state = Owner.ScrollBehavior?.State;
        if (_state is { })
            _state.PropertyChanged += StateChanged;
    }

    internal void OwnerChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == BottomAppBar.ScrollBehaviorProperty ||
            change.Property == BottomAppBarScrollBehavior.StateProperty)
            ObserveState();
        if (change.Property == BottomAppBar.ScrollBehaviorProperty ||
            change.Property == BottomAppBarScrollBehavior.StateProperty ||
            change.Property == BottomAppBarScrollBehavior.SnapAnimationSpecProperty ||
            change.Property == BottomAppBarScrollBehavior.FlingAnimationSpecProperty)
            _drag?.Cancel();
        if (Child is MaterialSurface { Child: AppBarBottomRow row })
            row.InvalidateMeasure();
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var owner = Owner;
        var scale = LayoutHelper.GetLayoutScale(this);
        Child!.Measure(availableSize);
        _fullHeight = Child.DesiredSize.Height;
        var height = MathUtils.DipToPx((float)_fullHeight, (float)scale);
        if (_state is { } && !owner.TouchExplorationEnabled)
            _state.HeightOffsetLimit = -height;
        var offset = owner.TouchExplorationEnabled ? 0 : _state?.HeightOffset ?? 0;
        return new Size(Child.DesiredSize.Width, Math.Max(0, MathUtils.RoundToInt(height + offset)) / scale);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // AppBar.kt's layout modifier shrinks the external size, placing the original
        // full-height Surface at (0,0). A floating bar may paint beyond its layout box;
        // a Scaffold docks that box to the window edge, which supplies the clipping.
        Child!.Arrange(new Rect(0, 0, finalSize.Width, _fullHeight));
        return finalSize;
    }
}

internal sealed class AppBarBottomRow : Panel
{
    public static readonly StyledProperty<double> FabHorizontalSpacingProperty =
        AvaloniaProperty.Register<AppBarBottomRow, double>(nameof(FabHorizontalSpacing));
    public double FabHorizontalSpacing
    {
        get => GetValue(FabHorizontalSpacingProperty);
        set => SetValue(FabHorizontalSpacingProperty, value);
    }

    public static readonly StyledProperty<double> FabVerticalOffsetProperty =
        AvaloniaProperty.Register<AppBarBottomRow, double>(nameof(FabVerticalOffset));
    public double FabVerticalOffset
    {
        get => GetValue(FabVerticalOffsetProperty);
        set => SetValue(FabVerticalOffsetProperty, value);
    }

    static AppBarBottomRow() => AffectsMeasure<AppBarBottomRow>(FabHorizontalSpacingProperty, FabVerticalOffsetProperty);

    private BottomAppBar Owner => (BottomAppBar)TemplatedParent!;
    private Control Actions => Children[0];

    private ContentPresenter Fab => (ContentPresenter)Children[1];
    private ContentPresenter Custom => (ContentPresenter)Children[2];

    private int _left, _right, _top, _bottom, _contentWidth, _contentHeight, _fabWidth, _fabHeight;
    private Thickness Padding => Owner.ContentPadding;

    protected override Size MeasureOverride(Size availableSize)
    {
        var owner = Owner;
        var scale = LayoutHelper.GetLayoutScale(this);
        int Px(double value) => MathUtils.DipToPx((float)value, (float)scale);
        if (!double.IsFinite(availableSize.Width))
            throw new InvalidOperationException("BottomAppBar requires bounded width.");
        var insets = owner.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty);
        _left = Px(insets.Left);
        _right = Px(insets.Right);
        _top = Px(insets.Top);
        _bottom = Px(insets.Bottom);
        var width = Math.Max(0, Px(availableSize.Width) - _left - _right);
        // Both upstream variants use windowInsetsPadding().height().padding(): padding
        // occupies the requested row height, while window insets surround that row.
        var fullContentHeight = double.IsFinite(availableSize.Height)
            ? Math.Min(
                Px(owner.EffectiveExpandedHeight),
                Math.Max(0, Px(availableSize.Height) - _top - _bottom))
            : Px(owner.EffectiveExpandedHeight);
        _contentHeight = Math.Max(0, fullContentHeight - Px(Padding.Top) - Px(Padding.Bottom));
        _contentWidth = Math.Max(0, width - Px(Padding.Left) - Px(Padding.Right));
        var custom = owner.HasCustomContent;
        Actions.IsVisible = Fab.IsVisible = !custom;
        Custom.IsVisible = custom;
        Fab.Content = custom ? null : owner.FloatingActionButton;
        Fab.ContentTemplate = custom ? null : owner.FloatingActionButtonTemplate;
        Custom.Content = custom ? owner.CustomContent : null;
        Custom.ContentTemplate = custom ? owner.CustomContentTemplate : null;
        if (custom)
            Custom.Measure(new Size(_contentWidth / scale, _contentHeight / scale));
        else
        {
            Fab.Measure(new Size(
                Math.Max(0, _contentWidth - Px(FabHorizontalSpacing)) / scale,
                Math.Max(0, _contentHeight - Px(FabVerticalOffset)) / scale));
            _fabWidth = Px(Fab.DesiredSize.Width);
            _fabHeight = Px(Fab.DesiredSize.Height);
            var hasFab = Fab.Content is { } || Fab.ContentTemplate is { };
            if (!hasFab)
                _fabWidth = _fabHeight = 0;
            Actions.Measure(
                new Size(Math.Max(0, _contentWidth - (hasFab ? _fabWidth + Px(FabHorizontalSpacing) : 0)) / scale, _contentHeight / scale));
        }

        return new Size(availableSize.Width, (_top + fullContentHeight + _bottom) / scale);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var owner = Owner;
        var scale = LayoutHelper.GetLayoutScale(this);
        int Px(double value) => MathUtils.DipToPx((float)value, (float)scale);
        var x = (FlowDirection == FlowDirection.RightToLeft ? _right : _left) + Px(Padding.Left);
        var y = _top + Px(Padding.Top);
        if (owner.HasCustomContent)
            Custom.Arrange(new Rect(x / scale, y / scale, _contentWidth / scale, _contentHeight / scale));
        else
        {
            var hasFab = Fab.Content is { } || Fab.ContentTemplate is { };
            var actionWidth = Math.Max(0, _contentWidth - (hasFab ? _fabWidth + Px(FabHorizontalSpacing) : 0));
            // Ordinary BottomAppBar centers its wrap-height actions Row inside the outer Row.
            // FlexibleBottomAppBar places its actions directly in the full-height Row.
            var actionHeight = owner is FlexibleBottomAppBar ? _contentHeight : Px(Actions.DesiredSize.Height);
            var actionY = y + MathUtils.RoundToInt((_contentHeight - actionHeight) / 2f);
            Actions.Arrange(new Rect(x / scale, actionY / scale, actionWidth / scale, actionHeight / scale));
            if (hasFab)
                Fab.Arrange(new Rect((x + actionWidth) / scale, (y + Px(FabVerticalOffset)) / scale, _fabWidth / scale, _fabHeight / scale));
        }

        return finalSize;
    }
}

internal sealed class AppBarActionsPanel : StackPanel
{
    public AppBarActionsPanel() => Orientation = Orientation.Horizontal;
    private BottomAppBar? _owner;
    private int[] _widths = [];
    private int _beforeLine;

    private static AppBarActionBox? ActionBox(Control container)
    {
        if (container is ContentPresenter presenter)
        {
            presenter.ApplyTemplate();
            return presenter.Child as AppBarActionBox;
        }
        return container as AppBarActionBox;
    }

    static AppBarActionsPanel() => AffectsMeasure<AppBarActionsPanel>(FlowDirectionProperty);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _owner = this.GetVisualAncestors().OfType<BottomAppBar>().FirstOrDefault();
        if (_owner is not null) _owner.PropertyChanged += OwnerChanged;
        InvalidateMeasure();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_owner is not null) _owner.PropertyChanged -= OwnerChanged;
        _owner = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == BottomAppBar.HorizontalArrangementProperty) InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var owner = _owner;
        var scale = LayoutHelper.GetLayoutScale(this);
        var spacing = MathUtils.DipToPx(owner?.HorizontalArrangement?.Spacing ?? 0, scale);
        var maximum = double.IsFinite(availableSize.Width) ? MathUtils.DipToPx(availableSize.Width, scale) : int.MaxValue;
        var fixedSpace = 0;
        var height = 0;
        var lastSpace = 0;
        var totalWeight = 0f;
        var weighted = new List<(int Index, float Weight, bool Fill)>();
        if (_widths.Length != Children.Count) _widths = new int[Children.Count];

        // RowColumnMeasurePolicy measures all unweighted children first, including
        // those declared after a weighted child. Spacing is counted in physical pixels.
        for (var i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            if (child.IsVisible && ActionBox(child) is { Weight: > 0 } box)
            {
                var weight = (float)Math.Min(float.MaxValue, box.Weight);
                totalWeight += weight;
                weighted.Add((i, weight, box.Fill));
                continue;
            }

            var remaining = maximum - fixedSpace;
            child.Measure(new Size(maximum == int.MaxValue ? double.PositiveInfinity : Math.Max(0, remaining) / scale,
                availableSize.Height));
            var width = _widths[i] = MathUtils.DipToPx(child.DesiredSize.Width, scale);
            lastSpace = Math.Min(spacing, Math.Max(0, remaining - width));
            fixedSpace += width + lastSpace;
            height = Math.Max(height, MathUtils.DipToPx(child.DesiredSize.Height, scale));
        }

        Size RowSize(long width)
        {
            _beforeLine = 0;
            var afterLine = 0;
            for (var i = 0; i < Children.Count; i++)
            {
                var child = Children[i];
                if (!child.IsVisible || ActionBox(child) is not { } box) continue;
                var size = new Size(_widths[i] / scale, child.DesiredSize.Height);
                if (!box.TryReadLine(size, scale, out var line) || line == int.MinValue) continue;
                _beforeLine = Math.Max(_beforeLine, line);
                afterLine = Math.Max(afterLine, MathUtils.DipToPx(size.Height, scale) - line);
            }
            return new Size(Math.Max(0, width) / scale, Math.Max(height, _beforeLine + afterLine) / scale);
        }

        if (weighted.Count == 0)
            return RowSize(fixedSpace - lastSpace);

        var spacingTotal = (long)spacing * (weighted.Count - 1);
        var remainingToTarget = Math.Max(0L, (maximum == int.MaxValue ? 0 : maximum) - fixedSpace - spacingTotal);
        var unitSpace = remainingToTarget / totalWeight;
        var remainder = remainingToTarget;
        foreach (var item in weighted)
        {
            _widths[item.Index] = MathUtils.RoundToInt(unitSpace * item.Weight);
            remainder -= _widths[item.Index];
        }

        var weightedSpace = spacingTotal;
        foreach (var item in weighted)
        {
            var correction = Math.Sign(remainder);
            remainder -= correction;
            var allocation = Math.Max(0, _widths[item.Index] + correction);
            var child = Children[item.Index];
            child.Measure(new Size(allocation / scale, availableSize.Height));
            var width = item.Fill ? allocation : MathUtils.DipToPx(child.DesiredSize.Width, scale);
            _widths[item.Index] = width;
            weightedSpace += width;
            height = Math.Max(height, MathUtils.DipToPx(child.DesiredSize.Height, scale));
        }

        weightedSpace = Math.Clamp(weightedSpace, 0, Math.Max(0, maximum - fixedSpace));
        return RowSize(fixedSpace + weightedSpace);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var owner = _owner;
        // TopAppBar shares this panel and has the fixed Arrangement.End action row.
        var arrangement = owner is null ? MaterialHorizontalArrangement.End : owner.HorizontalArrangement;
        if (arrangement is null) return finalSize; // Required theme input is not ready yet.
        var scale = LayoutHelper.GetLayoutScale(this);
        int Px(double value) => MathUtils.DipToPx((float)value, (float)scale);
        var size = Px(finalSize.Width);
        var widths = _widths;
        var positions = new int[widths.Length];
        arrangement.Arrange(scale, size, widths, FlowDirection, positions);
        for (var i = 0; i < widths.Length; i++)
        {
            // Arrangement returns physical coordinates; Avalonia mirrors the containing subtree.
            var x = FlowDirection == FlowDirection.RightToLeft ? size - positions[i] - widths[i] : positions[i];
            var height = Px(Children[i].DesiredSize.Height);
            var extra = Px(finalSize.Height) - height;
            var box = ActionBox(Children[i]);
            var slot = new Size(widths[i] / scale, height / scale);
            var y = box is not null && box.TryReadLine(slot, scale, out var line)
                ? line == int.MinValue ? 0 : _beforeLine - line
                : box?.VerticalAlignment switch
            {
                VerticalAlignment.Top => 0,
                VerticalAlignment.Bottom => extra,
                _ => MathUtils.RoundToInt(extra / 2f)
            };
            Children[i].Arrange(new Rect(x / scale, y / scale, widths[i] / scale, height / scale));
        }

        return finalSize;
    }
}
