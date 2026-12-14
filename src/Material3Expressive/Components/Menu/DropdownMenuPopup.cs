/* Menu.kt: DropdownMenuPopup / DropdownMenuPopupContent; Core Popup.skiko.kt.
 * Copyright 2024-2026 The Android Open Source Project; Apache-2.0. */
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Rendering;
using MaterialSpring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

/// <summary>A controlled menu popup with composable content and Material appearance motion.</summary>
/// <remarks>Like Compose, clicking an item does not implicitly dismiss the menu.</remarks>
public class DropdownMenuPopup : ItemsControl, IOverlayBackTarget
{
    public static readonly StyledProperty<bool> IsOpenProperty = AvaloniaProperty.Register<DropdownMenuPopup, bool>(nameof(IsOpen), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<Control?> PlacementTargetProperty = AvaloniaProperty.Register<DropdownMenuPopup, Control?>(nameof(PlacementTarget));
    public static readonly StyledProperty<Vector> OffsetProperty = AvaloniaProperty.Register<DropdownMenuPopup, Vector>(nameof(Offset));
    public static readonly StyledProperty<MenuAnchorPosition> AnchorPositionProperty = AvaloniaProperty.Register<DropdownMenuPopup, MenuAnchorPosition>(nameof(AnchorPosition), MenuAnchorPosition.Below);
    public static readonly StyledProperty<IDropdownMenuPositionProvider?> PositionProviderProperty = AvaloniaProperty.Register<DropdownMenuPopup, IDropdownMenuPositionProvider?>(nameof(PositionProvider));
    public static readonly StyledProperty<bool> IsPopupFocusableProperty = AvaloniaProperty.Register<DropdownMenuPopup, bool>(nameof(IsPopupFocusable), true);
    public static readonly StyledProperty<bool> RequireCaptureProtectionProperty = Dialog.RequireCaptureProtectionProperty.AddOwner<DropdownMenuPopup>();
    public static readonly DirectProperty<DropdownMenuPopup, bool> IsCaptureBlockedProperty =
        AvaloniaProperty.RegisterDirect<DropdownMenuPopup, bool>(nameof(IsCaptureBlocked), o => o.IsCaptureBlocked);
    public static readonly StyledProperty<bool> DismissOnBackProperty = AvaloniaProperty.Register<DropdownMenuPopup, bool>(nameof(DismissOnBack), true);
    public static readonly StyledProperty<bool> DismissOnPointerOutsideProperty = AvaloniaProperty.Register<DropdownMenuPopup, bool>(nameof(DismissOnPointerOutside), true);
    public static readonly StyledProperty<bool?> ConsumePointerInputOutsideProperty = AvaloniaProperty.Register<DropdownMenuPopup, bool?>(nameof(ConsumePointerInputOutside));
    public static readonly StyledProperty<bool> ClippingEnabledProperty = AvaloniaProperty.Register<DropdownMenuPopup, bool>(nameof(ClippingEnabled), true);
    public static readonly StyledProperty<bool> UsePlatformInsetsProperty = AvaloniaProperty.Register<DropdownMenuPopup, bool>(nameof(UsePlatformInsets), true);
    public static readonly StyledProperty<bool> UsePlatformDefaultWidthProperty = AvaloniaProperty.Register<DropdownMenuPopup, bool>(nameof(UsePlatformDefaultWidth));
    public static readonly DirectProperty<DropdownMenuPopup, bool> IsPresentedProperty = AvaloniaProperty.RegisterDirect<DropdownMenuPopup, bool>(nameof(IsPresented), o => o.IsPresented);
    internal static readonly StyledProperty<MaterialSpring?> ScaleAnimationProperty = AvaloniaProperty.Register<DropdownMenuPopup, MaterialSpring?>(nameof(ScaleAnimation));
    internal static readonly StyledProperty<MaterialSpring?> AlphaAnimationProperty = AvaloniaProperty.Register<DropdownMenuPopup, MaterialSpring?>(nameof(AlphaAnimation));
    public bool IsOpen { get => GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }
    public Control? PlacementTarget { get => GetValue(PlacementTargetProperty); set => SetValue(PlacementTargetProperty, value); }
    public Vector Offset { get => GetValue(OffsetProperty); set => SetValue(OffsetProperty, value); }
    public MenuAnchorPosition AnchorPosition { get => GetValue(AnchorPositionProperty); set => SetValue(AnchorPositionProperty, value); }
    public IDropdownMenuPositionProvider? PositionProvider { get => GetValue(PositionProviderProperty); set => SetValue(PositionProviderProperty, value); }
    public bool IsPopupFocusable { get => GetValue(IsPopupFocusableProperty); set => SetValue(IsPopupFocusableProperty, value); }
    /// <summary>Require window-lifetime platform capture protection before showing content. Defaults to false.</summary>
    public bool RequireCaptureProtection { get => GetValue(RequireCaptureProtectionProperty); set => SetValue(RequireCaptureProtectionProperty, value); }
    /// <summary>True while a requested presentation is withheld because protection could not be applied.</summary>
    public bool IsCaptureBlocked { get => _isCaptureBlocked; private set => SetAndRaise(IsCaptureBlockedProperty, ref _isCaptureBlocked, value); }
    public bool DismissOnBack { get => GetValue(DismissOnBackProperty); set => SetValue(DismissOnBackProperty, value); }
    public bool DismissOnPointerOutside { get => GetValue(DismissOnPointerOutsideProperty); set => SetValue(DismissOnPointerOutsideProperty, value); }
    public bool? ConsumePointerInputOutside { get => GetValue(ConsumePointerInputOutsideProperty); set => SetValue(ConsumePointerInputOutsideProperty, value); }
    public bool ClippingEnabled { get => GetValue(ClippingEnabledProperty); set => SetValue(ClippingEnabledProperty, value); }
    /// <summary>Positions and measures within the system bars. The keyboard does not inset a popup.</summary>
    public bool UsePlatformInsets { get => GetValue(UsePlatformInsetsProperty); set => SetValue(UsePlatformInsetsProperty, value); }
    public bool UsePlatformDefaultWidth { get => GetValue(UsePlatformDefaultWidthProperty); set => SetValue(UsePlatformDefaultWidthProperty, value); }
    public bool IsPresented { get => _isPresented; private set => SetAndRaise(IsPresentedProperty, ref _isPresented, value); }
    internal MaterialSpring? ScaleAnimation { get => GetValue(ScaleAnimationProperty); set => SetValue(ScaleAnimationProperty, value); }
    internal MaterialSpring? AlphaAnimation { get => GetValue(AlphaAnimationProperty); set => SetValue(AlphaAnimationProperty, value); }
    public event EventHandler<DismissRequestedEventArgs>? DismissRequested;

    private readonly Popup _popup;
    private OverlayPopupHost? _host;
    private Grid? _root;
    private Border? _presentation;
    private Control? _layer;
    private TopLevel? _topLevel;
    private PlatformWindowInsets? _insets;
    private Thickness _padding;
    private bool _recomposePending;
    private MutableTransitionState<bool>? _state;
    private Transition<bool>? _transition;
    private AnimationChildScope? _attachScope, _presentationScope;
    private bool _isCaptureBlocked;
    private bool _isPresented, _redirectingFocus;
    private float _backProgress;
    private IInputElement? _previousFocus;
    private Control? _lastFocus;
    private Rect? _lastAnchor;
    private Size _lastWindowSize;
    private readonly Border _inputShield = new() { Background = Brushes.Transparent, FlowDirection = FlowDirection.LeftToRight };
    private Panel? _shieldLayer;
    internal Popup Popup => _popup;
    internal Control? Presentation => _layer;
    internal float AppearanceScale { get; private set; } = .8f;
    internal float AppearanceAlpha { get; private set; }

    public DropdownMenuPopup()
    {
        _popup = new Popup { ShouldUseOverlayLayer = true, IsLightDismissEnabled = false,
            WindowManagerAddShadowHint = false, Placement = PlacementMode.Custom,
            CustomPopupPlacementCallback = PlacePopup };
        _popup.SetValue(OverlayBack.TargetProperty, this);
        OverlayOverflowStyle.Install(_popup);
        LogicalChildren.Add(_popup);
        // Items retain their logical owner after the presenter moves into Popup.
        AddHandler(KeyDownEvent, OnMenuKeyDown, RoutingStrategies.Bubble);
        LayoutUpdated += (_, _) => UpdatePosition();
    }

    protected override Size MeasureCore(Size availableSize) { ApplyTemplate(); return default; }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        ClosePresentation(true);
        _root?.Children.Remove(_popup);
        if (_presentation is not null) _presentation.RemoveHandler(KeyDownEvent, OnMenuKeyDown);
        _popup.Child = null;
        base.OnApplyTemplate(e);
        _root = e.NameScope.Find<Grid>("PART_Root");
        _presentation = e.NameScope.Find<Border>("PART_Presentation");
        _layer = e.NameScope.Find<Control>("PART_MenuLayer");
        if (_presentation is not null)
        {
            _root?.Children.Remove(_presentation);
            _popup.Child = _presentation;
            RenderOptions.SetRequiresFullOpacityHandling(_presentation, true);
            _presentation.AddHandler(KeyDownEvent, OnMenuKeyDown, RoutingStrategies.Bubble);
            KeyboardNavigation.SetTabNavigation(_presentation, KeyboardNavigationMode.Cycle);
        }
        _root?.Children.Add(_popup);
        UpdatePresentation();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attachScope = AnimationScope.CreateAttachment(this, "Dropdown menu");
        Dispatcher.UIThread.Post(() => { if (this.IsAttachedToVisualTree()) { ApplyTemplate(); UpdatePresentation(); } });
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ClosePresentation(true);
        IsCaptureBlocked = false;
        _attachScope?.Dispose(); _attachScope = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void BlockCapture()
    {
        ClosePresentation(true);
        IsCaptureBlocked = IsOpen;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsOpenProperty && !IsOpen) IsCaptureBlocked = false;
        if (change.Property == RequireCaptureProtectionProperty)
        {
            if (RequireCaptureProtection && IsPresented && TopLevel.GetTopLevel(this) is { } window)
                WindowCaptureProtection.Require(window, BlockCapture);
            else if (!RequireCaptureProtection && IsCaptureBlocked)
            {
                IsCaptureBlocked = false;
                UpdatePresentation();
            }
        }
        if (change.Property == IsOpenProperty || change.Property == IsPopupFocusableProperty || change.Property == DismissOnBackProperty)
            OverlayBackGesture.CancelFor(_popup);
        if (change.Property == IsOpenProperty && _presentation is not null && this.IsAttachedToVisualTree())
        {
            if (IsOpen && _backProgress != 0) { _backProgress = 0; UpdateAppearance(); }
            QueuePresentation();
        }
        if (change.Property == ScaleAnimationProperty || change.Property == AlphaAnimationProperty)
            UpdatePresentation();
        if (change.Property == PlacementTargetProperty)
        { ClosePresentation(true); UpdatePresentation(); }
        if (change.Property == IsPopupFocusableProperty && IsPresented && _presentation is not null)
        {
            _presentation.Focusable = IsPopupFocusable;
            _popup.TakesFocusFromNativeControl = IsPopupFocusable;
            if (IsPopupFocusable)
            {
                _previousFocus = _topLevel?.FocusManager?.GetFocusedElement();
                _presentation.Focus();
            }
            else if (_previousFocus is Control { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } previous
                && previous.IsAttachedToVisualTree()) previous.Focus();
        }
        if (change.Property == IsPopupFocusableProperty || change.Property == ConsumePointerInputOutsideProperty)
            UpdateInputShield();
        if (change.Property == OffsetProperty || change.Property == AnchorPositionProperty || change.Property == PositionProviderProperty
            || change.Property == FlowDirectionProperty || change.Property == ClippingEnabledProperty
            || change.Property == UsePlatformInsetsProperty || change.Property == UsePlatformDefaultWidthProperty) UpdatePosition(true);
    }

    private void QueuePresentation()
    {
        if (_recomposePending) return;
        if (!this.IsAttachedToVisualTree() || _attachScope is not { } scope
            || scope.Lifetime.IsCancellationRequested) return;
        _recomposePending = true;
        _ = scope.Launch(async ct =>
        {
            if (!await scope.WaitForNextFrameAsync(ct)) return;
            _recomposePending = false;
            UpdatePresentation();
        }, "Dropdown composition");
    }

    private void UpdatePresentation()
    {
        if (_presentation is null || _layer is null || !this.IsAttachedToVisualTree()) return;
        if (ScaleAnimation is null || AlphaAnimation is null) return;
        _state ??= new(false);
        if (!(_state.CurrentState || IsOpen))
        {
            var removedTransition = _transition is not null;
            // The guard belongs to the outer composable. Do not update a child Transition
            // that it removes. onDisposed completes that Transition's former target, while
            // the remembered MutableTransitionState outlives the popup composition.
            ClosePresentation(true, preserveState: true);
            _state.TargetState = IsOpen;
            if (removedTransition && _state.CurrentState) QueuePresentation();
            return;
        }
        _state.TargetState = IsOpen;
        if (_transition is not null || OverlayMount.DeferNestedOpen(this, UpdatePresentation)) return;
        var anchor = PlacementTarget ?? this.GetVisualParent() as Control;
        if (anchor is null || !anchor.IsAttachedToVisualTree()) return;
        if (_attachScope is not { } attachScope || attachScope.Lifetime.IsCancellationRequested) return;
        var window = TopLevel.GetTopLevel(anchor);
        if (window is null || window != TopLevel.GetTopLevel(this)) return;
        if (RequireCaptureProtection)
        {
            var state = _state;
            if (IsCaptureBlocked || !WindowCaptureProtection.Require(window, BlockCapture)) return;
            // Leave a replacement presentation or a newly queued close to its own frame.
            if (state != _state || state.TargetState != IsOpen || _transition is not null ||
                window != TopLevel.GetTopLevel(this) || window != TopLevel.GetTopLevel(anchor)) return;
        }
        _topLevel = window;
        _previousFocus = window.FocusManager?.GetFocusedElement();
        _popup.PlacementTarget = anchor;
        _popup.TakesFocusFromNativeControl = IsPopupFocusable;
        _presentation.Focusable = IsPopupFocusable;
        _topLevel.AddHandler(PointerPressedEvent, OnOutsidePressed, RoutingStrategies.Tunnel, true);
        _topLevel.AddHandler(GotFocusEvent, OnWindowFocus, RoutingStrategies.Bubble, true);
        _topLevel.BackRequested += OnBackRequested;
        _topLevel.LayoutUpdated += OnWindowLayout;
        _topLevel.PropertyChanged += OnWindowPropertyChanged;
        var motion = _presentationScope = attachScope.CreateChild("Dropdown presentation");
        ScaledLayerClip.Bind(motion, _layer);
        _transition = new Transition<bool>(_state, "DropDownMenu");
        var scale = _transition.AnimateValue(new FloatConverter(), open => open ? 1f : .8f,
            _ => Spec(ScaleAnimation!.Value));
        var alpha = _transition.AnimateValue(new FloatConverter(), open => open ? 1f : 0f,
            _ => Spec(AlphaAnimation!.Value));
        motion.SubscribeValue(scale, value => { AppearanceScale = value; UpdateAppearance(); });
        motion.SubscribeValue(alpha, value => { AppearanceAlpha = value; UpdateAppearance(); });
        AppearanceScale = _state.CurrentState ? 1 : .8f;
        AppearanceAlpha = _state.CurrentState ? 1 : 0; UpdateAppearance();
        _state.PropertyChanged += OnTransitionChanged;
        _insets = new PlatformWindowInsets(_topLevel, () => UpdatePosition(true));
        ConfigureViewport(AnchorBounds());
        _popup.Open();
        if (motion != _presentationScope) return;
        // Popup.Show attaches the host immediately, but during Window's initial layout
        // its template may not have attached Child yet. Find the host by the logical
        // parent assigned by Popup.Open, rather than walking Child's visual ancestors.
        _host = _topLevel.GetVisualDescendants().OfType<OverlayPopupHost>()
            .Single(h => ReferenceEquals(h.Parent, _popup));
        IsPresented = _popup.IsOpen;
        // The notification may unmount the popup or require protection that the host denies.
        if (motion != _presentationScope) return;
        UpdateInputShield();
        UpdatePosition(true);
        if (IsPopupFocusable) _presentation.Focus();
        if (motion != _presentationScope) return;
        var transition = _transition;
        _ = motion.Launch(ct => transition.RunAsync(motion, ct), "Dropdown appearance");
    }

    private static SpringSpec<float> Spec(MaterialSpring spec) => new(spec.DampingRatio, spec.Stiffness, .01f);
    private void OnTransitionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_state is { CurrentState: false, TargetState: false, IsIdle: true })
            Dispatcher.UIThread.Post(() => { if (!IsOpen && _state is { IsIdle: true }) ClosePresentation(true, preserveState: true); });
    }
    private void UpdateAppearance()
    {
        if (_layer is null) return;
        _layer.Opacity = Math.Clamp(AppearanceAlpha, 0, 1);
        var scale = AppearanceScale + (.8f - AppearanceScale) * _backProgress;
        _layer.RenderTransform = new ScaleTransform(scale, scale);
    }

    private void ClosePresentation(bool restoreFocus, bool preserveState = false)
    {
        var topLevel = _topLevel;
        var focused = topLevel?.FocusManager?.GetFocusedElement();
        var ownedFocus = focused is null || focused is Visual v && (_presentation == v || _presentation?.IsVisualAncestorOf(v) == true);
        if (topLevel is not null)
        {
            topLevel.RemoveHandler(PointerPressedEvent, OnOutsidePressed);
            topLevel.RemoveHandler(GotFocusEvent, OnWindowFocus);
            topLevel.BackRequested -= OnBackRequested;
            topLevel.LayoutUpdated -= OnWindowLayout;
            topLevel.PropertyChanged -= OnWindowPropertyChanged;
        }
        if (_state is not null) _state.PropertyChanged -= OnTransitionChanged;
        _transition = null;
        _presentationScope?.Dispose(); _presentationScope = null;
        if (!preserveState)
        {
            _state = null;
            _recomposePending = false;
        }
        _shieldLayer?.Children.Remove(_inputShield); _shieldLayer = null;
        _popup.Close(); _host = null; IsPresented = false;
        _backProgress = 0;
        _insets?.Dispose();
        _insets = null;
        MaterialWindowInsets.SetSceneInsets(this, null);
        _topLevel = null; _lastFocus = null; _lastAnchor = null;
        if (restoreFocus && ownedFocus && _previousFocus is Control { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } previous
            && previous.IsAttachedToVisualTree()) previous.Focus();
        _previousFocus = null;
    }

    internal virtual bool HandlesBack => IsPopupFocusable;
    bool IOverlayBackTarget.HandlesBack => HandlesBack;
    bool IOverlayBackTarget.CanPreviewBack => HandlesBack && IsOpen && IsPresented && DismissOnBack;
    void IOverlayBackTarget.PreviewBack(BackPreview preview)
    {
        // Keep the committed scale through the asynchronous exit. The normal
        // scale track still ends at .8 and the opacity track stays independent.
        if (!IsOpen) return;
        _backProgress = preview.Fraction;
        UpdateAppearance();
    }

    internal bool IsTopmost() => IsPresented && _host?.GetVisualParent() is { } layer &&
        OverlayBack.TopHost(layer) == _host;
    private void UpdateInputShield()
    {
        if (!IsPresented || !(ConsumePointerInputOutside ?? IsPopupFocusable))
        { _shieldLayer?.Children.Remove(_inputShield); _shieldLayer = null; return; }
        if (_shieldLayer is null)
        {
            var host = _host!;
            // The fixed OverlayPopupHost lives in PopupOverlayLayer (a Canvas). A transparent
            // sibling below this host blocks hit testing, including hover/wheel/touch, without
            // enabling native light-dismiss (which would close before the application's request).
            _shieldLayer = (Panel)host.GetVisualParent()!;
            _shieldLayer.Children.Insert(_shieldLayer.Children.IndexOf(host), _inputShield);
        }
        _inputShield.Width = _topLevel!.ClientSize.Width;
        _inputShield.Height = _topLevel.ClientSize.Height;
    }
    private void OnWindowFocus(object? sender, FocusChangedEventArgs e)
    {
        if (_redirectingFocus || !IsPopupFocusable || !IsTopmost() || e.Source is not Visual v) return;
        if (v == _presentation || _presentation!.IsVisualAncestorOf(v)) { _lastFocus = v as Control; return; }
        _redirectingFocus = true;
        try
        {
            if (_lastFocus is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } last && last.IsAttachedToVisualTree()) last.Focus();
            else _presentation!.Focus();
        }
        finally { _redirectingFocus = false; }
    }
    private void OnOutsidePressed(object? sender, PointerPressedEventArgs e)
    {
        // Core's scene layer bounds are the untransformed popup layout, not the scaled paint.
        if (!IsTopmost() || _presentation is null || new Rect(_presentation.Bounds.Size).Contains(e.GetPosition(_presentation))) return;
        // Decide consumption before invoking user code, which may close this popup synchronously.
        if (ConsumePointerInputOutside ?? IsPopupFocusable) e.Handled = true;
        if (DismissOnPointerOutside) DismissRequested?.Invoke(this, new(DismissReason.PointerOutside));
    }
    private void OnMenuKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsPopupFocusable || !IsTopmost()) return;
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (DismissOnBack) DismissRequested?.Invoke(this, new(DismissReason.Escape));
        }
        else if (e.Key == Key.Tab || this is DropdownMenu && e.Key is Key.Up or Key.Down)
        {
            // Avalonia 12.1.2 FocusHelpers.GetFocusParent follows Visual.Parent (logical
            // ownership), while its child search is visual. Items kept by the declaration
            // therefore restart at the first popup item. Traverse this popup's actual content
            // in tab order, preserving arbitrary focusable content and excluding disabled items.
            var candidates = _layer!.GetVisualDescendants().OfType<Control>()
                .Where(c => c.Focusable && c.IsTabStop && c.IsEffectivelyEnabled && c.IsEffectivelyVisible)
                .OrderBy(KeyboardNavigation.GetTabIndex).ToArray();
            var focused = _topLevel?.FocusManager?.GetFocusedElement();
            var index = Array.FindIndex(candidates, c => ReferenceEquals(c, focused));
            var backwards = e.Key == Key.Up || e.Key == Key.Tab && e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            if (candidates.Length > 0)
                candidates[backwards ? (index <= 0 ? candidates.Length - 1 : index - 1) : (index + 1) % candidates.Length]
                    .Focus(NavigationMethod.Tab, e.KeyModifiers);
            e.Handled = true;
        }
    }
    private void OnBackRequested(object? sender, RoutedEventArgs e)
    {
        if (e.Handled || !IsPopupFocusable || !IsPresented || _host?.GetVisualParent() is not { } layer ||
            OverlayBack.TopHost(layer, forBack: true) != _host) return;
        e.Handled = true;
        if (IsOpen && DismissOnBack) DismissRequested?.Invoke(this, new(DismissReason.Back));
    }
    private void OnWindowLayout(object? sender, EventArgs e) => UpdatePosition();
    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        // WindowBase.HandleActivated restores the window focus scope before setting
        // IsActive. An overlay opened during initial layout must take focus afterwards.
        if (e.Property == WindowBase.IsActiveProperty && e.NewValue is true && IsPopupFocusable && IsTopmost())
            (_lastFocus ?? _presentation)?.Focus();
    }
    private Rect AnchorBounds()
    {
        var anchor = _popup.PlacementTarget!;
        return new(anchor.PhysicalOriginIn(_topLevel!)!.Value, anchor.Bounds.Size);
    }
    internal void UpdatePosition(bool force = false)
    {
        if (!IsPresented || _topLevel is null) return;
        if (_popup.PlacementTarget?.IsAttachedToVisualTree() != true) { ClosePresentation(true); return; }
        var bounds = AnchorBounds();
        if (!force && _lastAnchor == bounds && _lastWindowSize == _topLevel.ClientSize) return;
        _lastAnchor = bounds; _lastWindowSize = _topLevel.ClientSize;
        UpdateInputShield();
        ConfigureViewport(bounds);
        _popup.PlacementRect = null; _popup.PlacementRect = bounds;
    }
    private void ConfigureViewport(Rect bounds)
    {
        var client = _topLevel!.ClientSize;
        _padding = _insets!.Read(UsePlatformInsets);
        MaterialWindowInsets.SetSceneInsets(this, _padding);
        var viewport = client.Deflate(_padding);
        _popup.MaxWidth = UsePlatformDefaultWidth ? Math.Min(viewport.Width, PopupLayout.PlatformWidth(client)) : viewport.Width;
        _popup.MaxHeight = viewport.Height;
        ConfigurePopupConstraints(_popup, bounds, client, _topLevel.RenderScaling);
    }
    internal virtual void ConfigurePopupConstraints(Popup popup, Rect anchor, Size window, double density) { }
    internal virtual IDropdownMenuPositionProvider CreatePositionProvider(double density) =>
        new DropdownMenuPositionProvider(AnchorPosition, Offset, density, horizontalMargin: this is DropdownMenu ? 0 : 8);
    private void PlacePopup(CustomPopupPlacement placement) =>
        MenuPlacement.Place(placement, new PopupLayout(_topLevel!, _padding), AnchorBounds(),
            PositionProvider ?? CreatePositionProvider(_topLevel!.RenderScaling), _layer,
            FlowDirection == FlowDirection.RightToLeft, ClippingEnabled);
}

/// <summary>Baseline Material dropdown: surface, intrinsic-width column and vertical scrolling.</summary>
public class DropdownMenu : DropdownMenuPopup
{
    public static readonly StyledProperty<MaterialShape?> ShapeProperty = AvaloniaProperty.Register<DropdownMenu, MaterialShape?>(nameof(Shape));
    /// <summary>Container outline; null preserves CornerRadius and the current theme.</summary>
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public static readonly StyledProperty<double> TonalElevationProperty = AvaloniaProperty.Register<DropdownMenu, double>(nameof(TonalElevation));
    public static readonly StyledProperty<double> ShadowElevationProperty = AvaloniaProperty.Register<DropdownMenu, double>(nameof(ShadowElevation));
    public static readonly StyledProperty<Vector> ScrollOffsetProperty = AvaloniaProperty.Register<DropdownMenu, Vector>(nameof(ScrollOffset), defaultBindingMode: BindingMode.TwoWay);
    public double TonalElevation { get => GetValue(TonalElevationProperty); set => SetValue(TonalElevationProperty, value); }
    public double ShadowElevation { get => GetValue(ShadowElevationProperty); set => SetValue(ShadowElevationProperty, value); }
    public Vector ScrollOffset { get => GetValue(ScrollOffsetProperty); set => SetValue(ScrollOffsetProperty, value); }
}

// The peer belongs to the presented popup subtree, not the zero-sized declaration.
internal sealed class DropdownMenuPresenter : Border
{
    protected override Size MeasureOverride(Size availableSize)
    {
        ChildConstraints.Apply(Child, availableSize);
        return base.MeasureOverride(availableSize);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);
    private sealed class Peer(DropdownMenuPresenter owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Menu;
        protected override string GetClassNameCore() => nameof(DropdownMenu);
    }
}
