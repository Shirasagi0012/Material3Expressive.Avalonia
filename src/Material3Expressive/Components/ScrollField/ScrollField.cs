using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Input;
using SmoothScroll.Avalonia.Interaction;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

/// <summary>A cyclic, vertically paged selection field. Give the field a finite height.</summary>
public partial class ScrollField : TemplatedControl, ISharedFocusIndication, IPagerNestedScroll
{
    bool IScrollGestureSource.IsWaitingForDrag(IPointer pointer) => _pointer == pointer && !_dragging;
    Orientation? IScrollGestureSource.GestureAxis => IsEffectivelyEnabled && State is { PageSize: > 0 } ? Orientation.Vertical : null;

    (float Fraction, float Size, float Stride) IPagerNestedScroll.Grid => (State!.OffsetFraction, State.PageSize, State.PageSize);
    bool IPagerNestedScroll.IsScrollInProgress => State?.IsScrollInProgress == true;
    float IPagerNestedScroll.DispatchPixels(float amount) => State!.Consume(amount);
    Task IPagerNestedScroll.SnapAsync(CancellationToken token) => State!.FlingAsync(0, 0, token, dispatchRelease: false);

    public static readonly StyledProperty<PagerSaveState?> SavedStateProperty =
        AvaloniaProperty.Register<ScrollField, PagerSaveState?>(nameof(SavedState));
    /// <summary>Optional application-owned state. Restore the saved page when supplied and
    /// automatically keep the position up to date while this pager is active.</summary>
    public PagerSaveState? SavedState { get => GetValue(SavedStateProperty); set => SetValue(SavedStateProperty, value); }

    public static readonly StyledProperty<ScrollFieldState?> StateProperty = AvaloniaProperty.Register<ScrollField, ScrollFieldState?>(nameof(State));
    public static readonly StyledProperty<IDataTemplate?> ItemTemplateProperty = AvaloniaProperty.Register<ScrollField, IDataTemplate?>(nameof(ItemTemplate));
    public static readonly StyledProperty<Func<int, string>?> OptionDescriptionProperty = AvaloniaProperty.Register<ScrollField, Func<int, string>?>(nameof(OptionDescription));
    public static readonly StyledProperty<MaterialInteractionSource?> InteractionSourceProperty = AvaloniaProperty.Register<ScrollField, MaterialInteractionSource?>(nameof(InteractionSource));
    public static readonly StyledProperty<Color> SelectedContentColorProperty = AvaloniaProperty.Register<ScrollField, Color>(nameof(SelectedContentColor));
    public static readonly StyledProperty<Color> DisabledSelectedContentColorProperty = AvaloniaProperty.Register<ScrollField, Color>(nameof(DisabledSelectedContentColor));
    public static readonly StyledProperty<Color> UnselectedContentColorProperty = AvaloniaProperty.Register<ScrollField, Color>(nameof(UnselectedContentColor));
    public static readonly StyledProperty<Color> DisabledUnselectedContentColorProperty = AvaloniaProperty.Register<ScrollField, Color>(nameof(DisabledUnselectedContentColor));
    public static readonly StyledProperty<IBrush?> DisabledBackgroundProperty = AvaloniaProperty.Register<ScrollField, IBrush?>(nameof(DisabledBackground));
    public IBrush? DisabledBackground { get => GetValue(DisabledBackgroundProperty); set => SetValue(DisabledBackgroundProperty, value); }
    internal static readonly StyledProperty<double> ItemHeightProperty = AvaloniaProperty.Register<ScrollField, double>(nameof(ItemHeight));
    internal double ItemHeight { get => GetValue(ItemHeightProperty); set => SetValue(ItemHeightProperty, value); }
    public ScrollFieldState? State { get => GetValue(StateProperty); set => SetValue(StateProperty, value); }
    /// <summary>Receives <see cref="ScrollFieldItem"/>. Null renders an animated, two-digit number.</summary>
    public IDataTemplate? ItemTemplate { get => GetValue(ItemTemplateProperty); set => SetValue(ItemTemplateProperty, value); }
    /// <summary>Accessible description of each option; defaults to the localized numeric index.</summary>
    public Func<int, string>? OptionDescription { get => GetValue(OptionDescriptionProperty); set => SetValue(OptionDescriptionProperty, value); }
    /// <summary>Focus interactions of the field. Page clicks and pager drags have independent sources.</summary>
    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }
    public Color SelectedContentColor { get => GetValue(SelectedContentColorProperty); set => SetValue(SelectedContentColorProperty, value); }
    public Color DisabledSelectedContentColor { get => GetValue(DisabledSelectedContentColorProperty); set => SetValue(DisabledSelectedContentColorProperty, value); }
    public Color UnselectedContentColor { get => GetValue(UnselectedContentColorProperty); set => SetValue(UnselectedContentColorProperty, value); }
    public Color DisabledUnselectedContentColor { get => GetValue(DisabledUnselectedContentColorProperty); set => SetValue(DisabledUnselectedContentColorProperty, value); }
    private ScrollFieldPanel? _panel;
    private MaterialSurface? _indication;
    private IndicationSourceBinding _indicationSource;
    private readonly MaterialInteractionSource _localSource = new();
    private MaterialInteractionEvent.Focus? _focus;
    private MaterialInteractionSource? _focusSource;
    private readonly VelocityTracker _velocity = new();
    private IPointer? _pointer;
    private Point _down, _last;
    private bool _dragging;
    private bool _takingCapture;
    internal ScrollInput ScrollInput { get; }

    public ScrollField()
    {
        AddHandler(PointerPressedEvent, PointerDown, RoutingStrategies.Tunnel);
        // Claim the scroll before the clicked page cancels its own press on leaving its bounds.
        AddHandler(PointerMovedEvent, PointerMove, RoutingStrategies.Tunnel, true);
        AddHandler(PointerReleasedEvent, PointerUp, RoutingStrategies.Tunnel);
        AddHandler(Thumb.DragStartedEvent, (_, _) => CancelPointer(), RoutingStrategies.Bubble, true);
        AddHandler(PointerCaptureLostEvent, (_, e) => { if (!_takingCapture && e.Source == this && _pointer == e.Pointer) CancelPointer(settle: true); });
        ScrollInput = new(this, vertical: true, delta =>
            State is { PageSize: > 0 } state && (delta < 0
                ? state.CurrentPage > 0 || state.OffsetFraction > 0
                : state.CurrentPage < ScrollFieldState.PageCount - 1 || state.OffsetFraction < 0), ScrollNonTouchAsync);
    }
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_panel is not null) _panel.Owner = null;
        base.OnApplyTemplate(e);
        _panel = e.NameScope.Find<ScrollFieldPanel>("PART_Pages");
        if (_panel is not null) _panel.Owner = this;
        _indication = e.NameScope.Find<MaterialSurface>("PART_Indication");
        if (this.IsAttachedToVisualTree()) _indication?.ConnectInteraction(this);
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _indicationSource.Connect(this, InteractionSource ?? _localSource);
        // Let the controller classify the focus navigation before publishing Focus.
        // Pointer focus reaches the source but must not light up the field.
        AddHandler(GotFocusEvent, FocusReceived, RoutingStrategies.Bubble, handledEventsToo: true);
        _indication?.ConnectInteraction(this);
        AttachState(State);
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        RemoveHandler(GotFocusEvent, FocusReceived);
        CancelPointer(); EndFocus(); DetachState(State);
        _indicationSource.Disconnect(this);
        base.OnDetachedFromVisualTree(e);
    }
    private void AttachState(ScrollFieldState? state)
    {
        if (state is null) return;
        state.Attach(this);
        state.LayoutChanged += StateChanged;
        if (SavedState is { PageCount: > 0 } saved) state.RestorePage(saved);
        else StateChanged();
    }
    private void DetachState(ScrollFieldState? state)
    {
        if (state is null) return;
        state.LayoutChanged -= StateChanged; state.Detach(this);
    }
    // A number may overlap a neighbouring page. Let only the slot receive hits.
    internal ScrollFieldNumber CreateNumber(ScrollFieldItem item, int index) => new()
    {
        Index = index,
        IsHitTestVisible = false,
        [!ScrollFieldNumber.IsSelectedProperty] = item[!ScrollFieldItem.IsSelectedProperty],
        [!ScrollFieldNumber.SelectedContentColorProperty] = this[!SelectedContentColorProperty],
        [!ScrollFieldNumber.UnselectedContentColorProperty] = this[!UnselectedContentColorProperty],
        [!ScrollFieldNumber.DisabledSelectedContentColorProperty] = this[!DisabledSelectedContentColorProperty],
        [!ScrollFieldNumber.DisabledUnselectedContentColorProperty] = this[!DisabledUnselectedContentColorProperty]
    };

    internal event Action? SelectionChanged;
    // Theme setters can invalidate the panel before the state joins the visual tree.
    // Only the attached state's own notifications may replace a saved position.
    private void StateChanged()
    {
        if (State is { } state)
        {
            SavedState?.Save(state.CurrentPage, state.OffsetFraction, ScrollFieldState.PageCount);
            _panel?.UpdateSelection(state);
        }
        InvalidatePages();
    }
    private void InvalidatePages() { _panel?.InvalidateMeasure(); SelectionChanged?.Invoke(); }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == StateProperty)
        {
            if (this.IsAttachedToVisualTree())
            {
                ScrollInput.Cancel();
                CancelPointer();
                DetachState(change.GetOldValue<ScrollFieldState?>());
            }
            // Detached panels retain their realized pages. Their option indices
            // and click handlers both belong to the state that created them.
            _panel?.ClearPages();
            if (this.IsAttachedToVisualTree()) AttachState(State);
        }
        if (change.Property == SavedStateProperty && this.IsAttachedToVisualTree() &&
            State is { } state && SavedState is { } saved)
        {
            if (saved.PageCount > 0) state.RestorePage(saved);
            else StateChanged();
        }
        if (change.Property == ItemTemplateProperty) _panel?.ClearPages();
        if (change.Property == ItemHeightProperty || change.Property == ItemTemplateProperty ||
            change.Property == SelectedContentColorProperty || change.Property == UnselectedContentColorProperty) InvalidatePages();
        if (change.Property == InteractionSourceProperty)
        {
            EndFocus();
            if (this.IsAttachedToVisualTree()) _indicationSource.Connect(this, InteractionSource ?? _localSource);
        }
        if (change.Property == IsEffectivelyEnabledProperty)
        {
            if (!IsEffectivelyEnabled) { ScrollInput.Cancel(); CancelPointer(); EndFocus(); }
            _panel?.InvalidateMeasure();
        }
    }
    protected override void OnLostFocus(FocusChangedEventArgs e) { EndFocus(); base.OnLostFocus(e); }
    private void FocusReceived(object? sender, FocusChangedEventArgs e)
    {
        if (!IsFocused || !IsEffectivelyEnabled || _focus is not null) return;
        _focusSource = InteractionSource ?? _localSource;
        _focusSource.Emit(_focus = new());
    }
    private void EndFocus()
    {
        var focus = _focus; var source = _focusSource; _focus = null; _focusSource = null;
        if (focus is not null) source?.Emit(new MaterialInteractionEvent.Unfocus(focus));
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!e.Handled && IsEffectivelyEnabled && State is { } state && e.Key is Key.Up or Key.Down)
        {
            AnimatePage(state.TargetPage + (e.Key == Key.Down ? 1 : -1)); e.Handled = true;
        }
        base.OnKeyDown(e);
    }
    internal void AnimatePage(int page)
    {
        if (State is not { } state || !this.IsAttachedToVisualTree()) return;
        _ = ScrollInput.Motion.Launch(async token =>
        {
            try { await state.AnimateToPageAsync(page, token); }
            catch (OperationCanceledException) { }
        }, "Scroll field selection");
    }
    private void PointerDown(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Mouse || _pointer is not null || State is not { PageSize: > 0 } state || !IsEffectivelyEnabled) return;
        if (IScrollGestureSource.IsReserved(this, e.Source, Orientation.Vertical)) return;
        if (TopLevel.GetTopLevel(this) is not { } root) return;
        _pointer = e.Pointer; _down = _last = e.GetPosition(root);
        _velocity.Begin(e.Timestamp, (float)_down.Y * state.Density, root.PointToScreen(default).Y);
        if (state.IsScrollInProgress) StartDrag(e);
    }
    private void StartDrag(PointerEventArgs e)
    {
        ScrollInput.Cancel();
        var state = State!;
        state.BeginDrag();
        // A state observer may replace the field or detach it during the notification.
        if (_pointer != e.Pointer || State != state || !this.IsAttachedToVisualTree() || !IsEffectivelyEnabled) return;
        _dragging = true;
        // Transferring a pressed page's capture also notifies its ancestors of capture loss.
        _takingCapture = true;
        try { e.Pointer.Capture(this); }
        finally { _takingCapture = false; }
        e.Handled = true;
    }
    private void PointerMove(object? sender, PointerEventArgs e)
    {
        if (_pointer != e.Pointer || State is not { } state || TopLevel.GetTopLevel(this) is not { } root) return;
        var point = e.GetPosition(root);
        _velocity.Move(e.Timestamp, (float)point.Y * state.Density, root.PointToScreen(default).Y);
        if (!_dragging)
        {
            if (!PointerSlop.TryCross(e.Pointer.Type, point.Y - _down.Y, out var slop)) return;
            StartDrag(e);
            if (!_dragging || _pointer != e.Pointer) return;
            _last = new(_down.X, _down.Y + slop);
        }
        // requestScrollToPage cancels the current scroll mutation, not the pointer gesture.
        // The next delta re-enters UserInput scrolling from the requested position.
        if (!state.IsScrollInProgress) state.BeginDrag();
        if (_pointer != e.Pointer || State != state || !this.IsAttachedToVisualTree() || !IsEffectivelyEnabled) return;
        ScrollInput.Move((float)(_last.Y - point.Y) * state.Density, state.Consume);
        _last = point;
        e.Handled = true;
    }
    private void PointerUp(object? sender, PointerReleasedEventArgs e)
    {
        if (_pointer != e.Pointer || State is not { } state) return;
        var dragging = _dragging; _pointer = null; _dragging = false;
        if (!dragging) return;
        var delta = (float)(e.GetPosition(Avalonia.Controls.TopLevel.GetTopLevel(this)).Y - _down.Y) * state.Density;
        var velocity = -_velocity.Calculate(e.Timestamp);
        if (e.Pointer.Captured == this) e.Pointer.Capture(null);
        e.Handled = true;
        Settle(velocity, delta);
    }
    internal void CancelPointer(bool settle = false)
    {
        var pointer = _pointer; var dragging = _dragging;
        _pointer = null; _dragging = false;
        if (pointer?.Captured == this) pointer.Capture(null);
        if (dragging)
        {
            State?.CancelScroll();
            if (settle && this.IsAttachedToVisualTree()) Settle(0, 0);
        }
    }
    private void Settle(float velocity, float delta)
    {
        if (State is not { } state) return;
        _ = ScrollInput.Motion.Launch(async token =>
        {
            try { await state.FlingAsync(velocity, delta, token); }
            catch (OperationCanceledException) { }
        }, "Scroll field release");
    }

    private async Task ScrollNonTouchAsync(NonTouchMotion motion, CancellationToken lifetime)
    {
        if (State is not { } state) return;
        var velocity = 0f;
        var completed = await state.ScrollInputAsync(async (scope, token) =>
        {
            velocity = await motion.ScrollAsync(scope, amount => ScrollInput.Move(amount, state.Consume), token);
        }, lifetime);
        if (completed && !lifetime.IsCancellationRequested && State == state) Settle(velocity, 0);
    }
}

/// <summary>Data supplied to a field's item template. Selection changes retain the same item instance.</summary>
public sealed class ScrollFieldItem : AvaloniaObject
{
    public static readonly DirectProperty<ScrollFieldItem, bool> IsSelectedProperty = AvaloniaProperty.RegisterDirect<ScrollFieldItem, bool>(nameof(IsSelected), i => i.IsSelected);
    public static readonly DirectProperty<ScrollFieldItem, bool> IsEnabledProperty = AvaloniaProperty.RegisterDirect<ScrollFieldItem, bool>(nameof(IsEnabled), i => i.IsEnabled);
    private bool _selected, _enabled;
    internal ScrollFieldItem(int index, bool selected, bool enabled) { Index = index; _selected = selected; _enabled = enabled; }
    public bool IsEnabled => _enabled;
    internal void SetEnabled(bool enabled) => SetAndRaise(IsEnabledProperty, ref _enabled, enabled);
    public int Index { get; }
    public bool IsSelected => _selected;
    internal void SetSelected(bool selected) => SetAndRaise(IsSelectedProperty, ref _selected, selected);
}

internal sealed class ScrollFieldPanel : Panel
{
    internal ScrollField? Owner { get; set; }
    private readonly Dictionary<int, (ClickableSurface View, ScrollFieldItem Item)> _pages = [];
    internal void ClearPages() { Children.Clear(); _pages.Clear(); InvalidateMeasure(); }

    internal void UpdateSelection(ScrollFieldState state)
    {
        // Existing pages observe currentPage during composition, before the
        // layout pass. A newly visible page starts with the current value below.
        foreach (var (page, entry) in _pages)
            entry.Item.SetSelected(page == state.CurrentPage);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Owner is not { State: { } state } owner || owner.ItemHeight <= 0) { ClearPages(); return default; }
        if (!double.IsFinite(availableSize.Height)) throw new InvalidOperationException("ScrollField requires a finite height.");
        var density = state.Density;
        state.Configure(MathUtils.RoundToInt((float)owner.ItemHeight * density), MathUtils.DipToPx(availableSize.Height, density));
        var first = state.FirstVisiblePage; var last = state.LastVisiblePage;
        foreach (var page in _pages.Keys.Where(p => p < first || p > last).ToArray()) { Children.Remove(_pages[page].View); _pages.Remove(page); }
        for (var page = first; page <= last; page++)
        {
            if (!_pages.TryGetValue(page, out var entry))
            {
                var item = new ScrollFieldItem(page % state.ItemCount, page == state.CurrentPage, owner.IsEffectivelyEnabled);
                var view = new ScrollFieldPage { Content = item, ContentTemplate = owner.ItemTemplate,
                    Focusable = false, Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                MaterialInteractiveSize.SetMinimum(view, 0);
                if (owner.ItemTemplate is null) view.Content = owner.CreateNumber(item, item.Index);
                view.Click += (_, e) =>
                {
                    if (!ReferenceEquals(e.Source, view)) return;
                    // The upstream click maps the option into the CURRENT cycle, rather than
                    // navigating directly to the clicked virtual page at a wrapping boundary.
                    owner.AnimatePage(state.CurrentPage + item.Index - state.CurrentPage % state.ItemCount);
                };
                Children.Add(view); entry = (view, item); _pages.Add(page, entry);
            }
            entry.Item.SetEnabled(owner.IsEffectivelyEnabled);
            entry.View.Height = (double)state.PageSize / density;
            entry.View.Measure(new(availableSize.Width, (double)state.PageSize / density));
        }
        return new(Children.Select(c => c.DesiredSize.Width).DefaultIfEmpty(0).Max(), availableSize.Height);
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Owner is not { State: { } state, ItemHeight: > 0 } owner) return finalSize;
        var density = state.Density;
        // Foundation's VerticalScrollableClipShape permits 30 dp overflow on the cross axis.
        var inflate = MathUtils.RoundToInt(30 * density) / (double)density;
        Clip = new RectangleGeometry(new Rect(-inflate, 0, finalSize.Width + 2 * inflate, finalSize.Height));
        var offset = MathUtils.RoundToInt(state.OffsetFraction * state.PageSize);
        foreach (var (page, entry) in _pages)
        {
            var y = state.SnapPosition + (page - state.CurrentPage) * state.PageSize - offset;
            var width = Math.Min(finalSize.Width, entry.View.DesiredSize.Width);
            var x = MathUtils.CenterOffset(finalSize.Width, width, density);
            entry.View.Arrange(new(x, (double)y / density, width, (double)state.PageSize / density));
        }
        state.OnPlaced(owner);
        return finalSize;
    }
}

// wrapContentHeight(unbounded = true) follows clickable and semantics. Only the
// content presenter may exceed the slot. The page and its indication stay bounded.
internal sealed class ScrollFieldSlot : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var content = Children[0];
        content.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        Children[1].Measure(availableSize);
        return new Size(content.DesiredSize.Width, availableSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var content = Children[0];
        var density = LayoutHelper.GetLayoutScale(this);
        var y = MathUtils.RoundToInt((float)((finalSize.Height - content.DesiredSize.Height) * density / 2));
        content.Arrange(new Rect(0, y / density, finalSize.Width, content.DesiredSize.Height));
        Children[1].Arrange(new Rect(finalSize));
        return finalSize;
    }
}

// Clickable Box has bounded indication but does not clip its content like Surface does.
internal sealed class ScrollFieldPage : ClickableSurface
{
    public ScrollFieldPage() => MaterialInteraction.GetOrCreate(this).LazyIndication = true;
}
