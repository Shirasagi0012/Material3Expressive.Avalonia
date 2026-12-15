/* Portions translated from AndroidX TabRow.kt, Copyright 2022 The Android Open Source Project.
 * Apache License 2.0. Fixed source: docs/upstream-baseline.json. */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

internal sealed class TabRowChrome : Panel
{
    public static readonly StyledProperty<double> TabHorizontalPaddingProperty = AvaloniaProperty.Register<TabRowChrome, double>(nameof(TabHorizontalPadding));
    public double TabHorizontalPadding { get => GetValue(TabHorizontalPaddingProperty); set => SetValue(TabHorizontalPaddingProperty, value); }
    public static readonly StyledProperty<double> PrimaryIndicatorMinWidthProperty = AvaloniaProperty.Register<TabRowChrome, double>(nameof(PrimaryIndicatorMinWidth));
    public double PrimaryIndicatorMinWidth { get => GetValue(PrimaryIndicatorMinWidthProperty); set => SetValue(PrimaryIndicatorMinWidthProperty, value); }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if ((change.Property == TabHorizontalPaddingProperty || change.Property == PrimaryIndicatorMinWidthProperty) && Children.Count == 3)
        {
            Content.InvalidateMeasure();
            if (Content.GetVisualDescendants().OfType<TabRowItemsPanel>().FirstOrDefault() is { } items)
                items.HeaderMeasureInvalidated();
            InvalidateMeasure();
        }
    }
    public TabRowChrome()
    {
        AddHandler(PointerWheelChangedEvent, (_, e) =>
        {
            if (!Scrollable || e.Delta.X == 0 && (e.Delta.Y == 0 || !e.KeyModifiers.HasFlag(KeyModifiers.Shift))) return;
            if (Content.PreventsUserInput) e.Handled = true;
            else Content.InterruptScroll();
        }, RoutingStrategies.Tunnel);
    }
    public static readonly StyledProperty<Control?> OwnerProperty = AvaloniaProperty.Register<TabRowChrome, Control?>(nameof(Owner));
    public static readonly StyledProperty<IBrush?> ContentColorProperty = AvaloniaProperty.Register<TabRowChrome, IBrush?>(nameof(ContentColor));
    public Control? Owner { get => GetValue(OwnerProperty); set => SetValue(OwnerProperty, value); }
    public IBrush? ContentColor { get => GetValue(ContentColorProperty); set => SetValue(ContentColorProperty, value); }
    private Control? _observedOwner;
    internal bool OwnerAttached => _observedOwner is not null;
    internal Dock Placement => Owner is TabControl native ? native.TabStripPlacement : Dock.Top;
    internal bool IsSide => Placement is Dock.Left or Dock.Right;
    internal bool Scrollable => !IsSide && Owner is { } owner && TabRowAppearance.GetIsScrollable(owner);
    internal double EdgePadding => Owner is { } owner ? TabRowAppearance.GetEdgePadding(owner) : 0;
    internal double MinTabWidth => Owner is { } owner ? TabRowAppearance.GetMinTabWidth(owner) : 0;
    internal bool Primary => Owner is not { } owner || TabRowAppearance.GetVariant(owner) == TabRowVariant.Primary;
    internal bool Legacy => Owner is { } owner && TabRowAppearance.GetVariant(owner) == TabRowVariant.Legacy;
    internal bool MatchContentSize => !Legacy && (Owner is { } owner ? TabRowAppearance.GetIndicatorMatchContentSize(owner) ?? Primary : Primary);
    internal int SelectedIndex => Owner switch { TabRow row => row.SelectedIndex, TabControl native => native.SelectedIndex, _ => 0 };
    internal ScrollViewer Scroller => (ScrollViewer)Children[1];
    internal TabRowContent Content => (TabRowContent)Scroller.Content!;
    internal Control Indicator => Children[2];
    internal TabIndicatorLayout? CustomIndicator
    {
        get
        {
            ((TemplatedControl)Indicator).ApplyTemplate();
            return Indicator.GetVisualChildren().OfType<TabIndicatorLayout>().FirstOrDefault();
        }
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _observedOwner = Owner;
        if (_observedOwner is { } owner) owner.PropertyChanged += OwnerChanged;
        Scroller.ScrollChanged += ScrollChanged;
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // TemplateBinding can clear Owner before the visual detach notification.
        if (_observedOwner is { } owner) { owner.PropertyChanged -= OwnerChanged; owner.ClearValue(TabRowAppearance.TabPositionsProperty); }
        _observedOwner = null;
        Scroller.ScrollChanged -= ScrollChanged;
        base.OnDetachedFromVisualTree(e);
    }
    private void ScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        Content.ReadViewportOffset();
        InvalidateArrange();
    }
    private void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TabControl.TabStripPlacementProperty)
        {
            var wasSide = e.GetOldValue<Dock>() is Dock.Left or Dock.Right;
            if (wasSide != IsSide)
            {
                Owner?.ClearValue(TabRowAppearance.TabPositionsProperty);
                Content.ResetVariantMotion();
            }
            InvalidateMeasure();
            return;
        }
        if (e.Property == TabRowAppearance.VariantProperty &&
            (e.GetOldValue<TabRowVariant>() == TabRowVariant.Legacy || e.GetNewValue<TabRowVariant>() == TabRowVariant.Legacy))
            Content.ResetVariantMotion();
        if (e.Property == TabRowAppearance.ScrollStateProperty)
        {
            if (!Legacy) Content.ReplaceScrollState();
            return;
        }
        if (e.Property == TabRow.SelectedIndexProperty || e.Property == SelectingItemsControl.SelectedIndexProperty ||
            e.Property == TabRowAppearance.IndicatorProperty ||
            e.Property == TabRowAppearance.IndicatorMatchContentSizeProperty || e.Property == TabRowAppearance.VariantProperty || e.Property == TabRowAppearance.IsScrollableProperty ||
            e.Property == TabRowAppearance.EdgePaddingProperty || e.Property == TabRowAppearance.MinTabWidthProperty)
        {
            Content.InvalidateMeasure();
            Content.GetVisualDescendants().OfType<TabRowItemsPanel>().FirstOrDefault()?.InvalidateMeasure();
            InvalidateMeasure();
        }
    }
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count != 3) return default;
        ScrollViewer.SetHorizontalScrollBarVisibility(Scroller, Scrollable ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled);
        Children[1].Measure(availableSize);
        Children[0].Measure(IsSide
            ? new Size(Scroller.DesiredSize.Width, availableSize.Height)
            : new Size(Legacy && Scrollable ? Content.DesiredSize.Width : availableSize.Width, Scroller.DesiredSize.Height));
        // Empty fixed rows have zero height even though the divider has an independent height.
        return Children[1].DesiredSize;
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (IsSide)
        {
            var width = Children[0].DesiredSize.Width;
            Children[0].Arrange(new Rect(Placement == Dock.Left ? finalSize.Width - width : 0, 0, width, finalSize.Height));
            Scroller.Arrange(new Rect(finalSize));
            return finalSize;
        }
        var scale = LayoutHelper.GetLayoutScale(this);
        var height = Content.LayoutHeight;
        var dy = (MathUtils.DipToPx(finalSize.Height, scale) - MathUtils.DipToPx(height, scale)) / 2 / scale;
        Children[0].ZIndex = Scrollable && !Legacy ? -1 : 1;
        Children[2].ZIndex = 2;
        Children[0].Arrange(new Rect(Legacy && Scrollable ? -Scroller.Offset.X : 0,
            Placement == Dock.Bottom ? 0 : (Scrollable && !Legacy ? finalSize.Height : dy + height) - Children[0].DesiredSize.Height,
            Legacy && Scrollable ? Content.DesiredSize.Width : finalSize.Width, Children[0].DesiredSize.Height));
        Children[1].Arrange(new Rect(finalSize));
        Content.ArrangeIndicator(finalSize);
        Content.UpdateScroll();
        return finalSize;
    }
}

internal sealed class TabRowItemsPanel : StackPanel
{
    public TabRowItemsPanel() => Orientation = Orientation.Horizontal;
    internal TabPosition[] Positions { get; private set; } = [];
    internal double LayoutHeight => _height / LayoutHelper.GetLayoutScale(this);
    private int[] _widths = [];
    private int _height, _padding;
    private bool _measuringHeaders;
    internal void HeaderMeasureInvalidated()
    {
        if (!_measuringHeaders) InvalidateMeasure();
    }
    protected override void OnMeasureInvalidated()
    {
        base.OnMeasureInvalidated();
        // Content can change an intrinsic/indicator width without changing the row's
        // allocated size. Keep the enclosing offset node in the same measure pass.
        foreach (var ancestor in this.GetVisualAncestors().OfType<Control>())
        {
            ancestor.InvalidateMeasure();
            if (ancestor is TabRowContent) break;
        }
    }
    protected override Size MeasureOverride(Size availableSize)
    {
        _measuringHeaders = true;
        try
        {
            var chrome = this.GetVisualAncestors().OfType<TabRowChrome>().First();
            var scale = LayoutHelper.GetLayoutScale(this);
            int Px(double value) => MathUtils.DipToPx((float)value, (float)scale);
            foreach (var presenter in Children.OfType<ContentPresenter>()) presenter.UpdateChild();
            foreach (var child in Children.OfType<TemplatedControl>()) child.ApplyTemplate();
            // Native TabItem's template content becomes visual during its first measure.
            // Realize it before asking the Material header for intrinsic dimensions.
            foreach (var child in Children) child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var headers = Children.Select(child => child.GetVisualDescendants().OfType<TabHeader>().FirstOrDefault()).ToArray();
            var rowWidth = double.IsFinite(availableSize.Width) ? Px(availableSize.Width) : 0;
            var width = chrome.Scrollable ? int.MaxValue : Children.Count == 0 ? 0 : rowWidth / Children.Count;
            _height = 0;
            for (var index = 0; index < Children.Count; index++)
            {
                if (headers[index] is { } header) _height = Math.Max(_height, header.IntrinsicHeight(width, scale));
                else { Children[index].Measure(new Size(width == int.MaxValue ? double.PositiveInfinity : width / scale, double.PositiveInfinity)); _height = Math.Max(_height, Px(Children[index].DesiredSize.Height)); }
            }
            _padding = chrome.Scrollable ? Px(chrome.EdgePadding) : 0;
            _widths = new int[Children.Count]; Positions = new TabPosition[Children.Count];
            var left = chrome.Scrollable ? chrome.Legacy ? _padding / (float)scale : (float)chrome.EdgePadding : 0f;
            var legacyLeft = _padding;
            var extent = _padding * 2;
            for (var index = 0; index < Children.Count; index++)
            {
                var intrinsic = headers[index]?.IntrinsicWidth(chrome.Scrollable ? int.MaxValue : _height, scale) ?? Px(Children[index].DesiredSize.Width);
                var itemWidth = chrome.Scrollable ? Math.Max(Px(chrome.MinTabWidth), intrinsic) : width;
                var contentIntrinsic = chrome.Legacy && chrome.Scrollable
                    ? headers[index]?.IntrinsicWidth(_height, scale) ?? intrinsic : intrinsic;
                var contentWidth = chrome.Legacy && chrome.Scrollable
                    ? Math.Min(contentIntrinsic, itemWidth) / (float)scale - (float)(chrome.TabHorizontalPadding * 2)
                    : Math.Max((chrome.Scrollable ? intrinsic : Math.Min(intrinsic, width)) / (float)scale - (float)(chrome.TabHorizontalPadding * 2), (float)chrome.PrimaryIndicatorMinWidth);
                _widths[index] = itemWidth;
                // Intrinsic probes measure the presenters with different constraints. Replay
                // the real measure through every template wrapper, including Surface's Border,
                // even when the allocated tab size itself did not change.
                if (headers[index] is { } measuredHeader)
                {
                    measuredHeader.InvalidateMeasure();
                    foreach (var ancestor in measuredHeader.GetVisualAncestors().OfType<Control>().TakeWhile(control => control != Children[index]))
                        ancestor.InvalidateMeasure();
                }
                Children[index].InvalidateMeasure();
                Children[index].Measure(new Size(itemWidth / scale, _height / scale));
                Positions[index] = new TabPosition(chrome.Legacy && chrome.Scrollable ? legacyLeft / (float)scale : left,
                    itemWidth / (float)scale, contentWidth);
                legacyLeft += itemWidth;
                left += itemWidth / (float)scale; extent += itemWidth;
            }
            if (chrome.OwnerAttached && chrome.Owner is { } owner && !TabRowAppearance.GetTabPositions(owner).SequenceEqual(Positions))
                owner.SetValue(TabRowAppearance.TabPositionsProperty, Array.AsReadOnly(Positions));
            return new Size((chrome.Scrollable ? extent : rowWidth) / scale, _height / scale);
        }
        finally { _measuringHeaders = false; }
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        var scale = LayoutHelper.GetLayoutScale(this);
        var left = _padding;
        for (var index = 0; index < Children.Count; index++)
        {
            Children[index].Arrange(new Rect(left / scale, 0, _widths[index] / scale, _height / scale));
            left += _widths[index];
        }
        return finalSize;
    }
}

// The native ScrollViewer carries wheel/drag input. The Material offset/width and automatic
// centering tracks remain here, with DefaultSpatial and upstream pixel rounding.
internal sealed class TabRowContent : Panel
{
    public static readonly StyledProperty<Foundation.Motion.SpringSpec> IndicatorAnimationProperty = AvaloniaProperty.Register<TabRowContent, Foundation.Motion.SpringSpec>(nameof(IndicatorAnimation));
    public Foundation.Motion.SpringSpec IndicatorAnimation { get => GetValue(IndicatorAnimationProperty); set => SetValue(IndicatorAnimationProperty, value); }
    public static readonly StyledProperty<Foundation.Motion.SpringSpec> ScrollAnimationProperty = AvaloniaProperty.Register<TabRowContent, Foundation.Motion.SpringSpec>(nameof(ScrollAnimation));
    public Foundation.Motion.SpringSpec ScrollAnimation { get => GetValue(ScrollAnimationProperty); set => SetValue(ScrollAnimationProperty, value); }

    private Animatable<float>? _offset, _width;
    private TabRowScrollState? _scrollState, _internalScrollState;
    private IDisposable? _pendingScrollState;
    private AnimationChildScope? _attachScope;
    private AnimationChildScope? _indicatorScope;
    private int? _selectedForScroll;
    private int _scrollGeneration;
    private CancellationTokenSource? _centering;
    private readonly Dictionary<Animatable<float>, float> _requested = [];
    private TabRowChrome Chrome => this.GetVisualAncestors().OfType<TabRowChrome>().First();
    internal float IndicatorOffset => _offset?.Value ?? 0;
    internal float IndicatorWidth => _width?.Value ?? 0;
    internal double LayoutHeight { get; private set; }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IndicatorAnimationProperty || change.Property == ScrollAnimationProperty)
        {
            InvalidateMeasure();
            InvalidateArrange();
        }
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attachScope = AnimationScope.CreateAttachment(this, "Tab row content");
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ClearMotion();
        base.OnDetachedFromVisualTree(e);
    }
    private void ClearMotion()
    {
        ClearIndicatorMotion();
        _pendingScrollState?.Dispose();
        _pendingScrollState = null;
        SetScrollState(null);
        _internalScrollState = null;
        _attachScope?.Dispose(); _attachScope = null;
    }
    private void ClearIndicatorMotion()
    {
        _indicatorScope?.Dispose(); _indicatorScope = null;
        _offset = _width = null; _requested.Clear();
    }
    internal void ResetVariantMotion()
    {
        ClearMotion();
        if (this.IsAttachedToVisualTree()) _attachScope = AnimationScope.CreateAttachment(this, "Tab row content");
        Chrome.Scroller.Offset = default;
        InvalidateMeasure();
    }
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count != 1) return default;
        Children[0].Measure(availableSize);
        var desired = Children[0].DesiredSize;
        var chrome = Chrome;
        var items = chrome.IsSide ? null : this.GetVisualDescendants().OfType<TabRowItemsPanel>().FirstOrDefault();
        var positions = items?.Positions ?? [];
        LayoutHeight = items?.LayoutHeight ?? desired.Height;
        if (positions.Length == 0 || chrome.SelectedIndex < 0 || chrome.SelectedIndex >= positions.Length)
        {
            chrome.Indicator.IsVisible = false;
            return desired;
        }
        chrome.Indicator.IsVisible = true;
        var position = positions[chrome.SelectedIndex];
        var scale = LayoutHelper.GetLayoutScale(this);
        if (chrome.CustomIndicator is { } custom)
        {
            ClearIndicatorMotion();
            // TabIndicatorScope.tabIndicatorLayout receives the actual row constraints:
            // fixed rows use one tab width; scrollable rows use selected content width.
            // The custom layout can return a larger size, just like a Compose layout modifier.
            var maximumWidth = chrome.Legacy ? desired.Width
                : MathUtils.DipToPx(chrome.Scrollable ? position.ContentWidth : position.Width, scale) / scale;
            var minimumWidth = chrome.Scrollable && !chrome.Legacy ? 0 : maximumWidth;
            custom.SetLayoutContext(Array.AsReadOnly(positions), chrome.SelectedIndex, chrome.Scrollable,
                new Size(minimumWidth, chrome.Legacy ? LayoutHeight : 0), new Size(maximumWidth, LayoutHeight));
            chrome.Indicator.Measure(custom.MaximumSize);
            return desired;
        }
        var targetWidth = (float)(chrome.MatchContentSize ? position.ContentWidth : position.Width);
        if (this.IsAttachedToVisualTree() && _attachScope is { } attached && !attached.Lifetime.IsCancellationRequested)
        {
            var motion = _indicatorScope ??= attached.CreateChild("Default tab indicator");
            if (_offset is null)
            {
                _offset = new Animatable<float>(new FloatConverter(), (float)position.Left, VisibilityThresholds.Float);
                _width = new Animatable<float>(new FloatConverter(), targetWidth, VisibilityThresholds.Float);
                motion.SubscribeValue(_offset, _ => InvalidateMeasure());
                motion.SubscribeValue(_width, _ => InvalidateMeasure());
            }
            Animate(_width!, targetWidth, "Tab indicator width");
            Animate(_offset, (float)position.Left, "Tab indicator offset");
        }
        chrome.Indicator.Measure(new Size(Math.Max(0, MathUtils.DipToPx(_width?.Value ?? targetWidth, (float)scale)) / scale, LayoutHeight));
        return desired;
    }
    private void Animate(Animatable<float> track, float target, string label)
    {
        if (!this.IsAttachedToVisualTree() || _indicatorScope is not { } motion || motion.Lifetime.IsCancellationRequested
            || (_requested.TryGetValue(track, out var requested) ? requested : track.TargetValue) == target) return;
        var spec = IndicatorAnimation;
        if (!spec.IsReady) return;
        _requested[track] = target;
        // TabIndicatorOffsetNode launches animateTo directly; interruption retains velocity.
        _ = motion.Launch(async ct =>
        {
            // Apply the measure-triggered coroutine after the corresponding composition
            // frame. Its first animation frame is the next one, as in the Desktop node.
            if (!await motion.WaitForNextFrameAsync(ct)) return;
            // Both row variants publish TabPositions before measuring the offset node.
            // Intrinsic remeasurement does not add another animation-frame boundary.
            if (_requested[track] != target) return;
            // The legacy composed modifier uses animateDpAsState: cancelling the old
            // job clears velocity before the replacement, unlike the modern offset node.
            var legacy = Chrome.Legacy;
            if (legacy) await track.StopAsync();
            if (ct.IsCancellationRequested) return;
            await track.AnimateToAsync(motion, target, new SpringSpec<float>(spec.DampingRatio, spec.Stiffness, legacy ? 0.01f : 0.1f), cancellationToken: ct);
        }, label);
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Chrome.IsSide) return base.ArrangeOverride(finalSize);
        var scale = LayoutHelper.GetLayoutScale(this);
        var dy = (MathUtils.DipToPx(finalSize.Height, scale) - MathUtils.DipToPx(LayoutHeight, scale)) / 2 / scale;
        Children[0].Arrange(new Rect(0, dy, finalSize.Width, LayoutHeight));
        if (Chrome.Bounds.Width > 0) ArrangeIndicator(Chrome.Bounds.Size);
        return finalSize;
    }
    internal void ArrangeIndicator(Size finalSize)
    {
        var chrome = Chrome;
        var positions = this.GetVisualDescendants().OfType<TabRowItemsPanel>().FirstOrDefault()?.Positions ?? [];
        if (positions.Length == 0 || chrome.SelectedIndex < 0 || chrome.SelectedIndex >= positions.Length) return;
        var scale = LayoutHelper.GetLayoutScale(this);
        var position = positions[chrome.SelectedIndex];
        if (chrome.CustomIndicator is { } custom)
        {
            var actual = custom.MeasuredSize;
            var actualWidth = MathUtils.DipToPx(actual.Width, scale);
            var actualHeight = MathUtils.DipToPx(actual.Height, scale);
            var reportedWidth = Math.Clamp(actualWidth, MathUtils.DipToPx(custom.MinimumSize.Width, scale),
                MathUtils.DipToPx(custom.MaximumSize.Width, scale));
            var reportedHeight = Math.Clamp(actualHeight, MathUtils.DipToPx(custom.MinimumSize.Height, scale), MathUtils.DipToPx(LayoutHeight, scale));
            var outerOffset = chrome.Scrollable && !chrome.Legacy
                ? Math.Max(0, (MathUtils.DipToPx(position.Width, scale) - reportedWidth) / 2) : 0;
            var customCoercion = (reportedWidth - actualWidth) / 2;
            var horizontal = outerOffset + (FlowDirection == FlowDirection.RightToLeft
                ? reportedWidth - actualWidth - customCoercion : customCoercion);
            var rowY = (MathUtils.DipToPx(finalSize.Height, scale) - MathUtils.DipToPx(LayoutHeight, scale)) / 2;
            var vertical = rowY + (chrome.Placement == Dock.Bottom ? 0 : MathUtils.DipToPx(LayoutHeight, scale) - reportedHeight)
                + (reportedHeight - actualHeight) / 2;
            chrome.Indicator.Arrange(new Rect(horizontal / scale - chrome.Scroller.Offset.X,
                vertical / scale, actualWidth / scale, actualHeight / scale));
            return;
        }
        var width = MathUtils.DipToPx(IndicatorWidth, (float)scale) / scale;
        var dy = (MathUtils.DipToPx(finalSize.Height, scale) - MathUtils.DipToPx(LayoutHeight, scale)) / 2 / scale;
        var top = chrome.Placement == Dock.Bottom ? dy : dy + LayoutHeight - chrome.Indicator.DesiredSize.Height;
        if (chrome.Legacy)
        {
            // tabIndicatorOffset(TabPosition): fillMaxWidth -> wrapContentSize(BottomStart)
            // -> offset(animated left) -> width(animated width), with no selected-tab centering.
            chrome.Indicator.Arrange(new Rect(MathUtils.DipToPx(IndicatorOffset, (float)scale) / scale - chrome.Scroller.Offset.X,
                top, width, chrome.Indicator.DesiredSize.Height));
            return;
        }
        // Fixed TabRow places the offset node at start zero; scrollable rows center the
        // node in the selected tab before its animated start offset is applied.
        // Compose coerces the offset node's reported width to the outer constraints.
        // Its apparent-to-real offset centers the actual width inside that allocation.
        var tabPixels = MathUtils.DipToPx(position.Width, scale);
        var indicatorPixels = MathUtils.DipToPx(width, scale);
        // ScrollableTabRow constrains the offset node to ContentWidth, including the
        // secondary indicator. Its reported width and its actual animated width differ
        // during overshoot. Keep the two integer centering operations separate.
        var reportedPixels = chrome.Scrollable ? Math.Min(indicatorPixels, MathUtils.DipToPx(position.ContentWidth, scale)) : tabPixels;
        var outerCenter = chrome.Scrollable ? Math.Max(0, (tabPixels - reportedPixels) / 2) : 0;
        var coercion = (reportedPixels - indicatorPixels) / 2;
        var center = (outerCenter + (FlowDirection == FlowDirection.RightToLeft ? reportedPixels - indicatorPixels - coercion : coercion)) / scale;
        chrome.Indicator.Arrange(new Rect(center + MathUtils.DipToPx(IndicatorOffset, (float)scale) / scale - chrome.Scroller.Offset.X,
            top, width, chrome.Indicator.DesiredSize.Height));
    }
    internal void ReplaceScrollState()
    {
        if (_scrollState is null || _attachScope is not { } scope || scope.Lifetime.IsCancellationRequested) return;
        // remember(scrollState, coroutineScope) replaces ScrollableTabData at the
        // next composition. Disconnect the old input immediately, retain the
        // painted offset and read only the final replacement at layout.
        _pendingScrollState = scope.ScheduleFrameCommit(() =>
        {
            _pendingScrollState = null;
            Chrome.InvalidateArrange();
        });
        SetScrollState(null);
    }

    private void SetScrollState(TabRowScrollState? state)
    {
        if (ReferenceEquals(_scrollState, state)) return;
        _scrollGeneration++;
        _centering?.Cancel();
        EndNativeGesture(cancelled: true);
        if (_scrollState is { } old) old.PropertyChanged -= ScrollStateChanged;
        _selectedForScroll = null;
        _scrollState = state;
        if (state is not null) state.PropertyChanged += ScrollStateChanged;
    }

    private void ScrollStateChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TabRowScrollState.ValueProperty && _scrollState is { } state)
            Chrome.Scroller.Offset = new Vector(state.Value / LayoutHelper.GetLayoutScale(this), 0);
    }

    internal void ReadViewportOffset()
    {
        if (_scrollState is { } state)
            state.SetViewportOffset(MathUtils.DipToPx(Chrome.Scroller.Offset.X, LayoutHelper.GetLayoutScale(this)));
    }

    internal void UpdateScroll()
    {
        var chrome = Chrome;
        if (_pendingScrollState is not null) return;
        if (!chrome.Scrollable || chrome.Owner is null)
        {
            SetScrollState(null);
            _internalScrollState = null;
            return;
        }

        var scale = LayoutHelper.GetLayoutScale(this);
        var scroller = chrome.Scroller;
        if (scroller.Viewport.Width <= 0 || _attachScope is not { } motion || motion.Lifetime.IsCancellationRequested) return;
        var state = (!chrome.Legacy ? TabRowAppearance.GetScrollState(chrome.Owner) : null)
            ?? (_internalScrollState ??= new TabRowScrollState());
        var replacing = !ReferenceEquals(state, _scrollState);
        SetScrollState(state);
        var visible = MathUtils.DipToPx(scroller.Viewport.Width, scale);
        state.SetLayout(MathUtils.DipToPx(scroller.Extent.Width, scale), visible);
        if (replacing) scroller.Offset = new Vector(state.Value / scale, 0);

        var positions = this.GetVisualDescendants().OfType<TabRowItemsPanel>().FirstOrDefault()?.Positions ?? [];
        if (chrome.SelectedIndex < 0 || chrome.SelectedIndex >= positions.Length || _selectedForScroll == chrome.SelectedIndex) return;
        var spec = ScrollAnimation;
        if (!spec.IsReady) return;
        var firstLayout = _selectedForScroll is null;
        _selectedForScroll = chrome.SelectedIndex;
        var generation = ++_scrollGeneration;
        var position = positions[chrome.SelectedIndex];
        var total = MathUtils.DipToPx(positions[^1].Right, scale) + MathUtils.DipToPx(chrome.EdgePadding, scale);
        var target = Math.Clamp(MathUtils.DipToPx(position.Left, scale) - (visible / 2 - MathUtils.DipToPx(position.Width, scale) / 2),
            0, Math.Max(0, total - visible));
        if (target == state.Value) return;
        _ = motion.Launch(async ct =>
        {
            // Later selections commit after the outgoing animation has consumed this frame.
            if (!firstLayout && !await motion.WaitForNextFrameAsync(ct)) return;
            if (generation != _scrollGeneration) return;
            using var centering = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _centering = centering;
            try
            {
                await state.AnimateScrollToAsync(target, motion, new SpringSpec<float>(spec.DampingRatio, spec.Stiffness, .01f), centering.Token);
            }
            finally
            {
                if (ReferenceEquals(_centering, centering)) _centering = null;
            }
        }, "Tab scroll target");
    }

    private int? _gestureId;
    private TaskCompletionSource? _gestureEnd;
    private bool _gestureAccepted;
    private (MaterialInteractionSource Source, MaterialInteractionEvent.DragStart Start)? _activeDrag;
    internal bool PreventsUserInput => _pendingScrollState is not null || _scrollState?.PreventsUserInput == true;

    internal bool AcceptNativeGesture(int id)
    {
        if (_scrollState is not { } state) return _pendingScrollState is null;
        if (_gestureId == id) return _gestureAccepted && !PreventsUserInput;
        EndNativeGesture(cancelled: true);
        _gestureId = id;
        if (PreventsUserInput) return false;
        _scrollGeneration++;
        var end = _gestureEnd = new TaskCompletionSource();
        _ = HoldGestureAsync();
        return _gestureAccepted;

        async Task HoldGestureAsync()
        {
            try
            {
                await state.ScrollAsync(async (_, token) =>
                {
                    if (!ReferenceEquals(_gestureEnd, end)) return;
                    _gestureAccepted = true;
                    var start = new MaterialInteractionEvent.DragStart();
                    _activeDrag = (state.InteractionSource, start);
                    state.InteractionSource.Emit(start);
                    try { await end.Task.WaitAsync(token); }
                    finally
                    {
                        if (ReferenceEquals(_gestureEnd, end))
                        {
                            _gestureAccepted = false;
                            EndNativeDrag(cancelled: token.IsCancellationRequested);
                        }
                    }
                }, MutatePriority.UserInput);
            }
            catch (OperationCanceledException) { } // Higher priority operation won the gesture.
        }
    }

    internal void EndNativeDrag(bool cancelled)
    {
        if (_activeDrag is not { } drag) return;
        _activeDrag = null;
        drag.Source.Emit(cancelled ? new MaterialInteractionEvent.DragCancel(drag.Start)
            : new MaterialInteractionEvent.DragStop(drag.Start));
    }

    internal void EndNativeGesture(int? id = null, bool cancelled = false)
    {
        if (id is not null && id != _gestureId) return;
        _gestureId = null;
        _gestureAccepted = false;
        var end = _gestureEnd;
        _gestureEnd = null;
        EndNativeDrag(cancelled);
        end?.TrySetResult();
    }

    internal void InterruptScroll()
    {
        _scrollGeneration++;
        _scrollState?.Stop();
    }
}
