using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Input;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

/// <summary>A wide rail which expands over the current TopLevel, with a dismissible scrim.</summary>
public partial class ModalWideNavigationRail : WideNavigationRail, IOverlayBackTarget
{
    internal static readonly StyledProperty<Foundation.Motion.SpringSpec> EffectsAnimationProperty = AvaloniaProperty.Register<ModalWideNavigationRail, Foundation.Motion.SpringSpec>(nameof(EffectsAnimation));
    internal Foundation.Motion.SpringSpec EffectsAnimation { get => GetValue(EffectsAnimationProperty); set => SetValue(EffectsAnimationProperty, value); }
    internal static readonly StyledProperty<Foundation.Motion.SpringSpec> OffsetAnimationProperty = AvaloniaProperty.Register<ModalWideNavigationRail, Foundation.Motion.SpringSpec>(nameof(OffsetAnimation));
    internal Foundation.Motion.SpringSpec OffsetAnimation { get => GetValue(OffsetAnimationProperty); set => SetValue(OffsetAnimationProperty, value); }
    public static readonly StyledProperty<Foundation.Rendering.MaterialShape?> CollapsedShapeProperty = AvaloniaProperty.Register<ModalWideNavigationRail, Foundation.Rendering.MaterialShape?>(nameof(CollapsedShape));
    public static readonly StyledProperty<Foundation.Rendering.MaterialShape?> ExpandedShapeProperty = AvaloniaProperty.Register<ModalWideNavigationRail, Foundation.Rendering.MaterialShape?>(nameof(ExpandedShape));
    public Foundation.Rendering.MaterialShape? CollapsedShape { get => GetValue(CollapsedShapeProperty); set => SetValue(CollapsedShapeProperty, value); }
    public Foundation.Rendering.MaterialShape? ExpandedShape { get => GetValue(ExpandedShapeProperty); set => SetValue(ExpandedShapeProperty, value); }
    public static readonly StyledProperty<bool> HideOnCollapseProperty = AvaloniaProperty.Register<ModalWideNavigationRail, bool>(nameof(HideOnCollapse));
    public static readonly StyledProperty<object?> ExpandedHeaderProperty = AvaloniaProperty.Register<ModalWideNavigationRail, object?>(nameof(ExpandedHeader));
    public static readonly StyledProperty<IDataTemplate?> ExpandedHeaderTemplateProperty = AvaloniaProperty.Register<ModalWideNavigationRail, IDataTemplate?>(nameof(ExpandedHeaderTemplate));
    public static readonly StyledProperty<double> ExpandedHeaderTopPaddingProperty = AvaloniaProperty.Register<ModalWideNavigationRail, double>(nameof(ExpandedHeaderTopPadding));
    public static readonly StyledProperty<IBrush?> ModalBackgroundProperty = AvaloniaProperty.Register<ModalWideNavigationRail, IBrush?>(nameof(ModalBackground));
    public static readonly StyledProperty<IBrush?> ModalForegroundProperty = AvaloniaProperty.Register<ModalWideNavigationRail, IBrush?>(nameof(ModalForeground));
    public static readonly StyledProperty<IBrush?> ScrimBrushProperty = AvaloniaProperty.Register<ModalWideNavigationRail, IBrush?>(nameof(ScrimBrush));
    public static readonly StyledProperty<CornerRadius> CollapsedCornerRadiusProperty = AvaloniaProperty.Register<ModalWideNavigationRail, CornerRadius>(nameof(CollapsedCornerRadius));
    public static readonly StyledProperty<CornerRadius> ExpandedCornerRadiusProperty = AvaloniaProperty.Register<ModalWideNavigationRail, CornerRadius>(nameof(ExpandedCornerRadius));
    public static readonly StyledProperty<bool> UseSoftwareKeyboardInsetProperty =
        Dialog.UseSoftwareKeyboardInsetProperty.AddOwner<ModalWideNavigationRail>();
    /// <summary>Keep the modal surface and scrim above the docked keyboard. Defaults to true.</summary>
    public bool UseSoftwareKeyboardInset { get => GetValue(UseSoftwareKeyboardInsetProperty); set => SetValue(UseSoftwareKeyboardInsetProperty, value); }
    public static readonly StyledProperty<bool> ShouldDismissOnBackPressProperty = AvaloniaProperty.Register<ModalWideNavigationRail, bool>(nameof(ShouldDismissOnBackPress), true);
    public bool HideOnCollapse { get => GetValue(HideOnCollapseProperty); set => SetValue(HideOnCollapseProperty, value); }
    public object? ExpandedHeader { get => GetValue(ExpandedHeaderProperty); set => SetValue(ExpandedHeaderProperty, value); }
    public IDataTemplate? ExpandedHeaderTemplate { get => GetValue(ExpandedHeaderTemplateProperty); set => SetValue(ExpandedHeaderTemplateProperty, value); }
    public double ExpandedHeaderTopPadding { get => GetValue(ExpandedHeaderTopPaddingProperty); set => SetValue(ExpandedHeaderTopPaddingProperty, value); }
    public IBrush? ModalBackground { get => GetValue(ModalBackgroundProperty); set => SetValue(ModalBackgroundProperty, value); }
    public IBrush? ModalForeground { get => GetValue(ModalForegroundProperty); set => SetValue(ModalForegroundProperty, value); }
    public IBrush? ScrimBrush { get => GetValue(ScrimBrushProperty); set => SetValue(ScrimBrushProperty, value); }
    public CornerRadius CollapsedCornerRadius { get => GetValue(CollapsedCornerRadiusProperty); set => SetValue(CollapsedCornerRadiusProperty, value); }
    public CornerRadius ExpandedCornerRadius { get => GetValue(ExpandedCornerRadiusProperty); set => SetValue(ExpandedCornerRadiusProperty, value); }
    public bool ShouldDismissOnBackPress { get => GetValue(ShouldDismissOnBackPressProperty); set => SetValue(ShouldDismissOnBackPressProperty, value); }

    private Grid? _templateRoot;
    private Control? _inline;
    private ModalWideNavigationRailOverlay? _overlay;
    private WideNavigationRailLayout? _modalLayout;
    private ItemsPresenter? _presenter;
    private ContentPresenter? _inlineHeader, _expandedHeader;
    private MaterialWindowInsetsPadding? _inlineInsets, _modalInsets;
    private readonly HashSet<Control> _modalColorItems = [];
    private readonly StyledElement _modalSlotColors = new();
    private Border? _expandedHeaderPadding, _scrim;
    private Control? _surface;
    private readonly Popup _popup = new();
    private TopLevel? _topLevel;
    private AnimationChildScope? _attachScope;
    private AnimatedState<float>? _position, _alpha;
    private Animatable<float>? _offset;
    private IDisposable? _offsetSubscription, _anchorCommit;
    private CancellationTokenSource? _flingCancellation;
    private bool _replacingState, _closingOverlay, _dragging, _moving;
    private float _width;
    private WideNavigationRailValue _anchorTarget;
    private IPointer? _pointer;
    private Point _down, _last;
    private readonly VelocityTracker _velocity = new();
    private Action? _restoreAfterDetach;
    internal bool IsMovingContent => _moving;
    internal bool IsModalVisible => _topLevel is not null;
    internal float PositionProgress => _position?.Value ?? (State.TargetValue == WideNavigationRailValue.Expanded ? 1 : 0);
    internal float ModalOffset => _offset?.Value ?? 0;
    internal float ScrimAlpha => _alpha?.Value ?? 0;
    // The modal template moves content between an inline host and a separate popup.
    // Its inset scopes must be ported at those hosts, not on the declaration owner.
    internal override bool ConsumesInlineInsets => false;
    internal override bool ComputeLayoutExpanded => false;
    protected override Type StyleKeyOverride => typeof(ModalWideNavigationRail);

    public ModalWideNavigationRail()
    {
        ContainerPrepared += MaterialWindowInsets.PrepareItemScope;
        _popup.SetValue(OverlayBack.TargetProperty, this);
        LogicalChildren.Add(_popup);
        // Direct control items remain logical children of this rail even in the dialog.
        // Supply only the modal surface's content color. Fonts, data and other inherited
        // values still come from the original rail, and the item's own styles take priority.
        ((ISetInheritanceParent)_modalSlotColors).SetParent(this);
        _modalSlotColors.Bind(TextElement.ForegroundProperty, this.GetObservable(ModalForegroundProperty));
    }

    static ModalWideNavigationRail() => AffectsMeasure<ModalWideNavigationRail>(HideOnCollapseProperty);
    protected override Size MeasureCore(Size availableSize)
    {
        ApplyTemplate(); // A hidden placeholder must still construct its modal host.
        MaterialWindowInsets.Refresh(this); // Re-round caller consumption after a density change.
        return HideOnCollapse ? default : base.MeasureCore(availableSize);
    }

    private void OnRootChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != TemplatedParentProperty || e.NewValue is not null || _templateRoot is null) return;
        _templateRoot.PropertyChanged -= OnRootChanged;
        CloseOverlay(false);
        RestoreItemColors();
        // The expanded header is assigned in code, so removing a TemplateBinding
        // does not detach a caller-owned control from the retired presenter.
        if (_expandedHeader is { Content: Control, ContentTemplate: null }) _expandedHeader.Content = null;
        if (_inline is { Parent: null })
        {
            // Avalonia's template walk cannot reset a detached ItemsPresenter.
            // Replacing its panel disposes the old generator and releases its controls.
            if (_presenter is not null) _presenter.ItemsPanel = new FuncTemplate<Panel?>(() => null);
            if (_inlineHeader is { Content: Control, ContentTemplate: null }) _inlineHeader.Content = null;
        }
        _templateRoot.Children.Remove(_popup);
        if (_overlay is not null)
        {
            _overlay.Owner = null;
            _overlay.DismissRequested -= OnModalDismissRequested;
            _overlay.Closed -= OnModalClosed;
            _overlay.RemoveHandler(PointerPressedEvent, OnPointerPressed);
            _overlay.RemoveHandler(PointerMovedEvent, OnPointerMoved);
            _overlay.RemoveHandler(PointerReleasedEvent, OnPointerReleased);
            _overlay.PointerCaptureLost -= OnPointerCaptureLost;
        }
        if (_scrim is not null)
        {
            _scrim.PointerReleased -= OnScrimReleased;
            if (_scrim is ModalWideNavigationRailScrim oldScrim) oldScrim.Owner = null;
        }
        _templateRoot = null;
        _overlay = null;
        _presenter = null;
        _inline = _surface = _backContent = null;
        _inlineInsets = _modalInsets = null;
        _inlineHeader = _expandedHeader = null;
        _modalLayout = null;
        _expandedHeaderPadding = _scrim = null;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _templateRoot = e.NameScope.Find<Grid>("PART_Root");
        if (_templateRoot is not null)
        {
            _templateRoot.PropertyChanged += OnRootChanged;
            _templateRoot.Children.Add(_popup);
        }
        _inline = e.NameScope.Find<Control>("PART_Inline");
        _overlay = e.NameScope.Find<ModalWideNavigationRailOverlay>("PART_Overlay");
        _modalLayout = e.NameScope.Find<WideNavigationRailLayout>("PART_ModalLayout");
        _presenter = e.NameScope.Find<ItemsPresenter>("PART_ItemsPresenter");
        _inlineHeader = e.NameScope.Find<ContentPresenter>("PART_Header");
        _expandedHeader = e.NameScope.Find<ContentPresenter>("PART_ExpandedHeader");
        _inlineInsets = e.NameScope.Find<MaterialWindowInsetsPadding>("PART_InlineInsets");
        _modalInsets = e.NameScope.Find<MaterialWindowInsetsPadding>("PART_ModalInsets");
        _expandedHeaderPadding = e.NameScope.Find<Border>("PART_ExpandedHeaderPadding");
        _surface = e.NameScope.Find<Control>("PART_ModalSurface");
        _backContent = e.NameScope.Find<Control>("PART_BackContent");
        _scrim = e.NameScope.Find<Border>("PART_Scrim");
        if (_overlay is not null)
        {
            // Do not park an inactive presentation under a hidden grid.
            // Its expanded header can itself contain an open overlay.
            _templateRoot?.Children.Remove(_overlay);
            // Core Dialog has a new LayoutNode root. Preserve theme/data inheritance,
            // but not the declaring layout's consumed insets.
            MaterialWindowInsets.SetSceneInsets(_overlay, default(Thickness));
            _overlay.SetKeyboardInset(KeyboardInset);
            _overlay.Owner = this;
            _overlay.DismissRequested += OnModalDismissRequested;
            _overlay.Closed += OnModalClosed;
            _overlay.AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, true);
            _overlay.AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel, true);
            _overlay.AddHandler(PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel, true);
            _overlay.PointerCaptureLost += OnPointerCaptureLost;
        }
        UpdateOwnInsets();
        if (_scrim is not null)
        {
            _scrim.PointerReleased += OnScrimReleased;
            if (_scrim is ModalWideNavigationRailScrim scrim) scrim.Owner = this;
        }
        InitializeMotion();
        RefreshPresentation();
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _restoreAfterDetach?.Invoke(); _restoreAfterDetach = null;
        base.OnAttachedToVisualTree(e);
        _attachScope = AnimationScope.CreateAttachment(this, "Modal wide rail");
        InitializeMotion();
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CloseOverlay(false);
        RestoreItemColors();
        _position?.Dispose(); _alpha?.Dispose();
        _position = _alpha = null; _offset = null; _width = 0;
        _offsetSubscription = null;
        _attachScope?.Dispose(); _attachScope = null;
        base.OnDetachedFromVisualTree(e);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        // Base notifies expansion before this method replaces the anchored offset.
        var replacingState = change.Property == StateProperty;
        if (replacingState) _replacingState = true;
        try { base.OnPropertyChanged(change); }
        finally { if (replacingState) _replacingState = false; }
        if (change.Property == AutomationProperties.NameProperty && _overlay is not null)
            OverlayStrings.NotifyPaneNameChanged(_overlay, AutomationProperties.GetName(_overlay), change.GetOldValue<string?>(), "WideNavigationRailPaneTitle");
        if (change.Property == HeaderProperty || change.Property == HeaderTemplateProperty || change.Property == ExpandedHeaderProperty
            || change.Property == ExpandedHeaderTemplateProperty || change.Property == ExpandedHeaderTopPaddingProperty)
            UpdateHeader();
        if (change.Property == StateProperty || change.Property == ShouldDismissOnBackPressProperty && !ShouldDismissOnBackPress)
            ReleaseBackPreview();
        if (change.Property == HideOnCollapseProperty)
        {
            if (!HideOnCollapse)
            {
                CancelAnchorInput();
                if (_offset is not null) _ = _offset.SnapToAsync(0);
            }
            else if (IsModalVisible) QueueAnchorUpdate();
            RefreshPresentation();
        }
        if (change.Property == WindowInsetsDefaults.KeyboardProperty || change.Property == UseSoftwareKeyboardInsetProperty)
            _overlay?.SetKeyboardInset(KeyboardInset);
        if (change.Property == ScrimBrushProperty && _scrim is ModalWideNavigationRailScrim) DrawScrim(ScrimAlpha);
        if (change.Property == MaterialWindowInsets.ConsumeInsetsProperty || change.Property == MaterialWindowInsets.ConsumePaddingProperty)
            UpdateOwnInsets();
        if (change.Property == EffectsAnimationProperty && EffectsAnimation.IsReady)
        {
            if (_position is { } position && position.TargetValue != (State.TargetValue == WideNavigationRailValue.Expanded ? 1f : 0f)) UpdateExpansion();
            UpdateScrim();
        }
        if (change.Property == OffsetAnimationProperty && OffsetAnimation.IsReady)
        {
            if (_dismissAtAnchor) DismissFromScrim();
            else if (_pendingDragSettle is { } pending && pending.StateTarget == State.TargetValue && !_dragging)
                SettleDrag(pending.Target, pending.Velocity);
            else if (!_dragging && HideOnCollapse && _offset is { } offset
                && offset.TargetValue != (State.TargetValue == WideNavigationRailValue.Collapsed ? -_width : 0))
            { _pendingDragSettle = null; AnimateOffset(State.TargetValue); }
        }
        if (change.Property == StateProperty)
        {
            // Upstream remember(state) recreates the anchored state for a new hoisted state.
            CancelAnchorInput();
            if (_offset is not null) _ = _offset.StopAsync();
            _offsetSubscription?.Dispose(); _offsetSubscription = null;
            _offset = null; _width = 0; _anchorTarget = State.TargetValue;
            _overlay?.InvalidateMeasure();
        }
    }
    private Thickness KeyboardInset => UseSoftwareKeyboardInset ? GetValue(WindowInsetsDefaults.KeyboardProperty) : default;

    private void UpdateOwnInsets()
    {
        // The caller's modifier is applied in both upstream branches. Only its own
        // add/union operations replay in Dialog; ancestor consumption stays inline.
        if (_modalInsets is null) return;
        MaterialWindowInsets.SetConsumePadding(_modalInsets, MaterialWindowInsets.GetConsumePadding(this));
        MaterialWindowInsets.SetConsumeInsets(_modalInsets, MaterialWindowInsets.GetConsumeInsets(this));
    }
    private void RestoreItemColors()
    {
        foreach (var item in _modalColorItems.ToArray()) RestoreItemColor(item);
    }
    private void OnModalItemDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is Control item) RestoreItemColor(item);
    }
    private void RestoreItemColor(Control item)
    {
        if (!_modalColorItems.Remove(item)) return;
        item.DetachedFromVisualTree -= OnModalItemDetached;
        ((ISetInheritanceParent)item).SetParent(item.Parent);
    }
    internal Thickness RemainingInsets(bool modal) =>
        (modal ? _modalInsets : _inlineInsets)?.GetValue(MaterialWindowInsets.UnconsumedInsetsProperty) ?? WindowInsets;

    internal void UpdateModalItemColors(WideNavigationRailItemsPanel? panel)
    {
        if (!this.IsAttachedToVisualTree() || _presenter?.GetVisualParent() is not WideNavigationRailLayout { IsModal: true })
        {
            RestoreItemColors();
            return;
        }
        if (panel is null) return;
        foreach (var item in panel.Children)
        {
            if (item.Parent != this || !_modalColorItems.Add(item)) continue;
            ((ISetInheritanceParent)item).SetParent(_modalSlotColors);
            item.DetachedFromVisualTree += OnModalItemDetached;
        }
    }
    internal override void UpdateExpansion()
    {
        base.UpdateExpansion();
        if (_backCommitted && State.TargetValue == WideNavigationRailValue.Expanded) ReleaseBackPreview();
        // The channel's anchoredDrag mutation replaces the entire fling, including
        // its finally block awaiting the hoisted state animation.
        if (HideOnCollapse && !_dragging)
        {
            _dismissAtAnchor = false;
            _flingCancellation?.Cancel();
        }
        if (!this.IsAttachedToVisualTree() || _position is null) return;
        var target = State.TargetValue == WideNavigationRailValue.Expanded ? 1f : 0f;
        var effects = EffectsAnimation;
        if (!effects.IsReady || _position.TargetValue == target) return;
        _position.UpdateTarget(target, Spring(effects));
        // Replacing State discards the previous offset after this notification.
        if (!_replacingState && IsModalVisible && HideOnCollapse && !_dragging) QueueAnchorUpdate();
    }
    private static SpringSpec<float> Spring(Foundation.Motion.SpringSpec spec)
    {
        return new SpringSpec<float>(spec.DampingRatio, spec.Stiffness, 0.01f);
    }
    private void InitializeMotion()
    {
        if (_position is not null || !this.IsAttachedToVisualTree()) return;
        _anchorTarget = State.TargetValue;
        var initial = State.TargetValue == WideNavigationRailValue.Expanded ? 1f : 0f;
        // animateFloatAsState accepts the recomposed target after the current frame. Both
        // the modal content and its scrim are driven by that composition.
        _position = AnimatedState.Create(this, initial, AnimationCommitPhase.AfterFrame,
            AnimationInterruptionMode.Restart, label: "Modal rail position");
        _position.ValueChanged += _ => RefreshPresentation();
        RefreshPresentation();
    }
    private void UpdateHeader()
    {
        if (_expandedHeader is null) return;
        _expandedHeader.ContentTemplate = ExpandedHeaderTemplate ?? HeaderTemplate;
        _expandedHeader.Content = ExpandedHeader ?? (Header is Control && HeaderTemplate is null ? null : Header);
        if (_expandedHeaderPadding is not null) _expandedHeaderPadding.Padding = new Thickness(0, ExpandedHeaderTopPadding, 0, 0);
    }
    private void RefreshPresentation()
    {
        if (_inline is not null && _templateRoot is not null)
        {
            if (HideOnCollapse && _inline.Parent == _templateRoot) _templateRoot.Children.Remove(_inline);
            else if (!HideOnCollapse && _inline.Parent is null) _templateRoot.Children.Insert(0, _inline);
        }
        if (_overlay is null || _modalLayout is null || !this.IsAttachedToVisualTree()) return;
        var visible = PositionProgress != 0;
        _modalLayout.Expanded = HideOnCollapse || PositionProgress >= 0.3f;
        if (visible && _topLevel is null) OpenOverlay();
        else if (!visible && _topLevel is not null) CloseOverlay(true);
        if (visible) UpdateScrim();
    }
    private void OpenOverlay()
    {
        if (_templateRoot is null || _overlay is null || _presenter is null || RailLayout is null || _modalLayout is null) return;
        if (OverlayMount.DeferNestedOpen(this, RefreshPresentation)) return;
        if (Header is Control && HeaderTemplate is null && ExpandedHeader is null && ExpandedHeaderTemplate is null)
            throw new InvalidOperationException("A Control header needs a separate ExpandedHeader. Use HeaderTemplate to create both instances from data.");
        if (Header is Control && ReferenceEquals(Header, ExpandedHeader))
            throw new InvalidOperationException("Header and ExpandedHeader must be separate Control instances.");
        UpdateHeader();
        var initialAnchor = _anchorTarget;
        _anchorTarget = State.TargetValue;
        _topLevel = TopLevel.GetTopLevel(this)!;
        _overlay.IsVisible = true;
        _overlay.Open(_popup, this, focusContent: false);
        ((ISetInheritanceParent)_overlay).SetParent(this);
        // Only the retained rail uses movableContentOf upstream. Hidden content is
        // composed afresh: reattachment initializes item motion at its current targets.
        MoveItems(RailLayout, _modalLayout, !HideOnCollapse);
        var initialAlpha = HideOnCollapse ? (initialAnchor == WideNavigationRailValue.Expanded ? 1f : 0f) : (PositionProgress >= .3f ? 1f : 0f);
        _alpha?.Dispose();
        _alpha = AnimatedState.Create(this, initialAlpha, AnimationCommitPhase.AfterFrame,
            AnimationInterruptionMode.Restart, label: "Modal rail scrim");
        _alpha.ValueChanged += DrawScrim;
        DrawScrim(_alpha.Value);
        // ModalWideNavigationRailState remains remembered while hidden content is absent.
        // Keep its anchors/offset across closes so reopening slides from the collapsed anchor.
        if (!HideOnCollapse) { _width = 0; _offset = null; }
        else if (_offset is not null) AnimateOffset(State.TargetValue);
        _overlay.InvalidateMeasure();
    }
    private void MoveItems(WideNavigationRailLayout from, WideNavigationRailLayout to, bool preserveMotion)
    {
        if (_presenter is null) return;
        _moving = preserveMotion;
        try
        {
            from.Children.Remove(_presenter);
            from.Children.Add(new Panel());
            to.Children.RemoveAt(1);
            to.Children.Add(_presenter);
            UpdateModalItemColors(ItemsPanelRoot as WideNavigationRailItemsPanel);
        }
        finally { _moving = false; }
    }
    private void CancelAnchorInput()
    {
        _anchorCommit?.Dispose(); _anchorCommit = null;
        _dismissAtAnchor = false;
        _pendingDragSettle = null;
        _flingCancellation?.Cancel();
        var captured = _dragging ? _pointer : null;
        _pointer = null; _dragging = false;
        captured?.Capture(null);
    }
    private void CloseOverlay(bool restoreFocus)
    {
        if (_topLevel is null || _overlay is null) return;
        ReleaseBackPreview();
        CancelAnchorInput();
        _closingOverlay = true;
        if (!restoreFocus && TopLevel.GetTopLevel(this) is null)
        {
            // Parent detach notifications precede child notifications. Reattach only
            // after that traversal, so feedback leases never see a half-detached tree.
            _overlay.Close(restoreFocus);
            _overlay.IsVisible = false;
            _restoreAfterDetach = () =>
            {
                if (_modalLayout is not null && RailLayout is not null) MoveItems(_modalLayout, RailLayout, false);
            };
            Dispatcher.UIThread.Post(() => { _restoreAfterDetach?.Invoke(); _restoreAfterDetach = null; });
        }
        else
        {
            if (_modalLayout is not null && RailLayout is not null) MoveItems(_modalLayout, RailLayout, restoreFocus && !HideOnCollapse);
            _overlay.Close(restoreFocus);
            _overlay.IsVisible = false;
        }
        _topLevel = null; _closingOverlay = false;
        _alpha?.Dispose(); _alpha = null;
        if (!HideOnCollapse)
        {
            if (_offset is not null) _ = _offset.StopAsync();
            _offsetSubscription?.Dispose(); _offsetSubscription = null;
            _offset = null; _width = 0;
        }
    }
    private void UpdateScrim(bool directAnchor = false)
    {
        if (!this.IsAttachedToVisualTree() || _alpha is null || !EffectsAnimation.IsReady) return;
        if (!HideOnCollapse || directAnchor)
        {
            // Pointer drag, fling and scrim dismissal mutate the anchored state directly.
            _anchorCommit?.Dispose(); _anchorCommit = null;
            SetScrimTarget(HideOnCollapse ? _anchorTarget == WideNavigationRailValue.Expanded : PositionProgress >= .3f);
        }
        else if (_alpha.TargetValue != (_anchorTarget == WideNavigationRailValue.Expanded ? 1f : 0f))
            QueueAnchorUpdate();
    }
    private void QueueAnchorUpdate()
    {
        // SideEffect sends the latest hoisted target through a conflated channel
        // after composition. Both the offset and the scrim observe that same write.
        if (_attachScope is not { } scope || scope.Lifetime.IsCancellationRequested) return;
        _anchorCommit ??= scope.ScheduleFrameCommit(() =>
        {
            _anchorCommit = null;
            if (!HideOnCollapse || _dragging || !IsModalVisible) return;
            if (_offset is not null && _anchorTarget != State.TargetValue)
                AnimateOffset(State.TargetValue, directAnchor: true);
            else SetScrimTarget(_anchorTarget == WideNavigationRailValue.Expanded);
        });
    }
    private void SetScrimTarget(bool visible)
    {
        var target = visible ? 1f : 0f;
        if (_alpha is { } alpha && alpha.TargetValue != target && EffectsAnimation.IsReady)
            alpha.UpdateTarget(target, Spring(EffectsAnimation));
    }
    private void DrawScrim(float alpha)
    {
        alpha = Math.Clamp(alpha, 0, 1);
        if (_scrim is ModalWideNavigationRailScrim { Child: DialogScrim paint } scrim) scrim.UpdatePaint(paint, ScrimBrush, alpha);
        else if (_scrim is not null) _scrim.Opacity = alpha;
    }
    internal void UpdateAnchors(double measuredWidth)
    {
        if (!this.IsAttachedToVisualTree() || _attachScope is not { } scope
            || scope.Lifetime.IsCancellationRequested) return;
        var width = (float)MathUtils.DipToPx(measuredWidth, LayoutHelper.GetLayoutScale(this));
        if (_width == width) return;
        _width = width;
        if (_offset is null)
        {
            _offset = new Animatable<float>(new FloatConverter(), HideOnCollapse && _anchorTarget == WideNavigationRailValue.Collapsed ? -width : 0, VisibilityThresholds.Float);
            _offsetSubscription = scope.SubscribeValue(_offset, _ => _overlay?.InvalidateArrange());
            if (HideOnCollapse) AnimateOffset(State.TargetValue);
        }
        else if (!_dragging)
        {
            if (_offset.IsRunning) AnimateOffset(_anchorTarget);
            else _ = _offset.SnapToAsync(HideOnCollapse && _anchorTarget == WideNavigationRailValue.Collapsed ? -width : 0);
        }
    }
    private void AnimateOffset(WideNavigationRailValue target, bool directAnchor = false)
    {
        if (!this.IsAttachedToVisualTree() || _offset is not { } track || _attachScope is not { } scope
            || scope.Lifetime.IsCancellationRequested) return;
        _flingCancellation?.Cancel();
        _anchorTarget = target;
        UpdateScrim(directAnchor);
        var offsetAnimation = OffsetAnimation;
        if (!offsetAnimation.IsReady) return;
        // Programmatic AnchoredDraggable.animateTo deliberately retains overshoot.
        track.UpdateBounds(default);
        _ = scope.Launch(async ct =>
        {
            Task? collapse = null;
            await track.AnimateToAsync(scope, HideOnCollapse && target == WideNavigationRailValue.Collapsed ? -_width : 0,
                Spring(offsetAnimation), initialVelocity: track.Velocity, cancellationToken: ct,
                block: _dismissAtAnchor ? frame =>
                {
                    // A Task continuation can run after frame commit. Only the final
                    // sample of the current anchor owns the handoff, never an interrupted run.
                    if (frame.IsRunning || !_dismissAtAnchor) return;
                    _dismissAtAnchor = false;
                    collapse = State.CollapseAsync(ct);
                } : null);
            if (collapse is not null) await collapse;
        }, "Modal rail offset");
    }
    private void OnScrimReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, _scrim) || e.InitialPressMouseButton != MouseButton.Left || ((Vector)(_down - e.GetPosition(_topLevel))).Length > PointerSlop.Touch) return;
        e.Handled = true;
        DismissFromScrim();
    }
    private bool _dismissAtAnchor;
    internal void DismissFromScrim()
    {
        if (!this.IsAttachedToVisualTree() || _attachScope is not { } scope
            || scope.Lifetime.IsCancellationRequested) return;
        if (HideOnCollapse)
        {
            _dismissAtAnchor = true;
            if (OffsetAnimation.IsReady) AnimateOffset(WideNavigationRailValue.Collapsed, directAnchor: true);
        }
        else _ = scope.Launch(State.CollapseAsync, "Modal rail dismiss");
    }
    private void OnModalDismissRequested(object? sender, DismissRequestedEventArgs e)
    {
        // Rail's common Escape path remains independent of its platform Back setting.
        if (e.Reason == DismissReason.Escape || e.Reason == DismissReason.Back && ShouldDismissOnBackPress)
            _ = State.CollapseAsync();
    }
    private void OnModalClosed(object? sender, EventArgs e)
    {
        if (!_closingOverlay) CloseOverlay(false);
    }
    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_overlay).Properties.IsLeftButtonPressed || _pointer is not null || _topLevel is not { } root) return;
        _down = _last = e.GetPosition(root);
        if (!HideOnCollapse || e.Source is not Visual visual || _surface is null || !(visual == _surface || _surface.IsVisualAncestorOf(visual))) return;
        _pointer = e.Pointer;
        _velocity.Begin(e.Timestamp, (float)(_down.X * root.RenderScaling), root.PointToScreen(default).X);
        if (_offset?.IsRunning == true) StartDrag(e);
    }
    private void StartDrag(PointerEventArgs e)
    {
        ReleaseBackPreview();
        _pendingDragSettle = null;
        _flingCancellation?.Cancel();
        _dragging = true;
        _dismissAtAnchor = false;
        _anchorCommit?.Dispose(); _anchorCommit = null;
        if (_offset is not null) _ = _offset.StopAsync();
        e.Pointer.Capture(_surface); e.Handled = true;
    }
    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pointer != e.Pointer || _offset is null || _topLevel is not { } root) return;
        var point = e.GetPosition(root);
        _velocity.Move(e.Timestamp, (float)(point.X * root.RenderScaling), root.PointToScreen(default).X);
        if (!_dragging)
        {
            if (!PointerSlop.TryCross(e.Pointer.Type, point.X - _down.X, out var slop)) return;
            StartDrag(e);
            _last = new Point(_down.X + slop, _down.Y);
        }
        var direction = FlowDirection == FlowDirection.RightToLeft ? -1 : 1;
        var value = Math.Clamp(ModalOffset + (float)((point.X - _last.X) * direction * LayoutHelper.GetLayoutScale(this)), -_width, 0);
        _ = _offset.SnapToAsync(value);
        _anchorTarget = Math.Abs(value + _width) < Math.Abs(value) ? WideNavigationRailValue.Collapsed : WideNavigationRailValue.Expanded;
        UpdateScrim(directAnchor: true); _last = point; e.Handled = true;
    }
    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_pointer != e.Pointer) return;
        var dragged = _dragging;
        _dragging = false; _pointer = null;
        // A click still needs its implicit capture until the child handles the release.
        if (!dragged) return;
        e.Pointer.Capture(null);
        e.Handled = true;
        var density = (float)LayoutHelper.GetLayoutScale(this);
        var velocity = _velocity.Calculate(e.Timestamp) * (FlowDirection == FlowDirection.RightToLeft ? -1 : 1);
        var target = velocity == 0 ? (ModalOffset < -_width / 2 ? WideNavigationRailValue.Collapsed : WideNavigationRailValue.Expanded)
            : Math.Abs(velocity) >= 125 * density ? (velocity < 0 ? WideNavigationRailValue.Collapsed : WideNavigationRailValue.Expanded)
            : velocity < 0 ? (Math.Abs(ModalOffset) >= _width * .5f ? WideNavigationRailValue.Collapsed : WideNavigationRailValue.Expanded)
            : (Math.Abs(ModalOffset + _width) >= _width * .5f ? WideNavigationRailValue.Expanded : WideNavigationRailValue.Collapsed);
        SettleDrag(target, velocity);
    }
    private (WideNavigationRailValue Target, float Velocity, WideNavigationRailValue StateTarget)? _pendingDragSettle;
    private void SettleDrag(WideNavigationRailValue target, float velocity)
    {
        if (!this.IsAttachedToVisualTree() || _offset is not { } track || _attachScope is not { } scope
            || scope.Lifetime.IsCancellationRequested) return;
        var offsetAnimation = OffsetAnimation;
        if (!offsetAnimation.IsReady) { _pendingDragSettle = (target, velocity, State.TargetValue); return; }
        _pendingDragSettle = null;
        _flingCancellation?.Cancel();
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(scope.Lifetime);
        _flingCancellation = cancellation;
        _ = scope.Launch(async lifetime =>
        {
            try
            {
                // SnapFlingBehavior.animateWithTarget animates consumed deltas. Its
                // anchoredDrag has no explicit target: the closest anchor follows offset.
                var distance = (target == WideNavigationRailValue.Collapsed ? -_width : 0) - track.Value;
                var consumedUpToNow = 0f;
                var animation = new AnimationState<float>(new FloatConverter(), 0f, AnimationVector.From([velocity]));
                var ct = cancellation.Token;
                Task? collapse = null;
                await SuspendAnimation.AnimateToAsync(scope, animation, distance,
                    Spring(offsetAnimation),
                    sequentialAnimation: velocity != 0, block: frame =>
                    {
                        var realValue = distance == 0 ? 0 : distance > 0 ? Math.Min(frame.Value, distance) : Math.Max(frame.Value, distance);
                        var delta = realValue - consumedUpToNow;
                        var value = Math.Clamp(track.Value + delta, -_width, 0);
                        var consumed = value - track.Value;
                        _ = track.SnapToAsync(value);
                        _anchorTarget = Math.Abs(value + _width) < Math.Abs(value) ? WideNavigationRailValue.Collapsed : WideNavigationRailValue.Expanded;
                        UpdateScrim(directAnchor: true);
                        if (Math.Abs(delta - consumed) > .5f || realValue != frame.Value) frame.CancelAnimation();
                        consumedUpToNow += consumed;
                        if (!frame.IsRunning && !ct.IsCancellationRequested && _anchorTarget == WideNavigationRailValue.Collapsed)
                            collapse = State.CollapseAsync(ct);
                    }, cancellationToken: ct);
                if (collapse is not null) await collapse;
            }
            finally
            {
                if (ReferenceEquals(_flingCancellation, cancellation)) _flingCancellation = null;
                cancellation.Dispose();
            }
        }, "Modal rail fling");
    }
    private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_pointer != e.Pointer || !_dragging) return;
        _pointer = null; _dragging = false;
        SettleDrag(ModalOffset < -_width / 2 ? WideNavigationRailValue.Collapsed : WideNavigationRailValue.Expanded, 0);
    }
}

internal sealed class ModalWideNavigationRailOverlay : ModalPresenter
{
    internal ModalWideNavigationRail? Owner;
    private string? DeclarationName => Owner is null ? null : AutomationProperties.GetName(Owner);
    public ModalWideNavigationRailOverlay() { Focusable = true; FocusAdorner = null; }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AutomationProperties.NameProperty)
            OverlayStrings.NotifyPaneNameChanged(this, change.GetOldValue<string?>(), DeclarationName, "WideNavigationRailPaneTitle");
    }
    protected override AutomationPeer OnCreateAutomationPeer() => new PanePeer(this);
    private sealed class PanePeer(ModalWideNavigationRailOverlay owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;
        protected override string GetNameCore() => OverlayStrings.PaneName(base.GetNameCore(), owner.DeclarationName, "WideNavigationRailPaneTitle");
    }
    private Thickness _keyboard;

    internal void SetKeyboardInset(Thickness value)
    {
        // WideNavigationRail.skiko.kt disables Dialog's system bars only.
        // Exclude the keyboard here so child safeDrawing does not reserve it again.
        if (_keyboard == value) return;
        _keyboard = value;
        if (value == default) ClearValue(WindowInsetsDefaults.KeyboardProperty);
        else SetValue(WindowInsetsDefaults.KeyboardProperty, default(Thickness));
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var viewport = availableSize.Deflate(_keyboard);
        foreach (var child in Children) child.Measure(viewport);
        Owner?.UpdateAnchors(Children[1].DesiredSize.Width);
        // Canvas may measure a newly inserted child once with unbounded constraints.
        // The overlay always occupies the current client area, independent of its rail width.
        return new Size(double.IsFinite(availableSize.Width) ? availableSize.Width : TopLevel.GetTopLevel(this)?.ClientSize.Width ?? 0,
            double.IsFinite(availableSize.Height) ? availableSize.Height : TopLevel.GetTopLevel(this)?.ClientSize.Height ?? 0);
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        var viewport = new Rect(finalSize).Deflate(_keyboard);
        var start = FlowDirection == FlowDirection.RightToLeft ? _keyboard.Right : _keyboard.Left;
        Children[0].Arrange(new Rect(start, viewport.Y, viewport.Width, viewport.Height));
        var surface = Children[1];
        var density = (float)LayoutHelper.GetLayoutScale(this);
        // draggableAnchors reverses RTL before roundToInt; Avalonia mirrors afterwards.
        var direction = FlowDirection == FlowDirection.RightToLeft ? -1 : 1;
        var x = direction * (double)MathUtils.RoundToInt(direction * (Owner?.ModalOffset ?? 0));
        surface.Arrange(new Rect(start + x / density, viewport.Y, surface.DesiredSize.Width, viewport.Height));
        Owner?.ArrangeBackPreview(density);
        return finalSize;
    }
}

internal sealed class ModalWideNavigationRailScrim : Border
{
    internal ModalWideNavigationRail? Owner;

    internal void UpdatePaint(DialogScrim paint, IBrush? brush, float alpha)
    {
        // This border owns pointer input; the child only draws the single modulated color.
        // A null background must keep the same hit geometry as an unpainted Border.
        Background = brush is null ? null : Brushes.Transparent;
        paint.PaintOpacity = alpha;
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AutomationProperties.NameProperty)
            OverlayStrings.NotifyPaneNameChanged(this, change.GetOldValue<string?>(), null, "CloseRail");
    }
    protected override AutomationPeer OnCreateAutomationPeer() => new ClosePeer(this);
    private sealed class ClosePeer(ModalWideNavigationRailScrim owner) : ControlAutomationPeer(owner), IInvokeProvider
    {
        // The fixed Scrim keeps its click semantics for the whole modal composition,
        // including transparent frames. Color.Unspecified removes the canvas altogether.
        private bool HasAction => owner.Owner is { IsModalVisible: true, ScrimBrush: not null }
            && owner.IsEffectivelyVisible && owner.IsAttachedToVisualTree();
        protected override bool IsControlElementCore() => HasAction;
        protected override bool IsContentElementCore() => HasAction;
        protected override object? GetProviderCore(Type type) =>
            type == typeof(IInvokeProvider) && !HasAction ? null : base.GetProviderCore(type);
        public void Invoke()
        {
            if (HasAction && owner.IsEffectivelyEnabled) owner.Owner!.DismissFromScrim();
        }
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
        protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : OverlayStrings.Get("CloseRail");
    }
}
