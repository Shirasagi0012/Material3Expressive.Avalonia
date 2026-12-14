using Material3Expressive.Foundation.Rendering;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using ComposeAnimation;
using Avalonia.VisualTree;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Overlays;
using MotionSpring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

/// <summary>A focusable search popup anchored to the SearchBar sharing its State.</summary>
/// <remarks>The declaration takes no layout space. Escape and outside presses animate the shared state to collapsed.</remarks>
public class ExpandedDockedSearchBar : ContentControl
{
    public static readonly StyledProperty<MaterialShape?> ShapeProperty = MaterialSurface.ShapeProperty.AddOwner<ExpandedDockedSearchBar>();
    /// <summary>Explicit search outline; null uses CornerRadius. Full-screen variants use this as the collapsed shape.</summary>
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }

    public static readonly StyledProperty<SearchBarState?> StateProperty = SearchBar.StateProperty.AddOwner<ExpandedDockedSearchBar>();
    public static readonly StyledProperty<object?> InputFieldProperty = DockedSearchBar.InputFieldProperty.AddOwner<ExpandedDockedSearchBar>();
    public static readonly StyledProperty<IDataTemplate?> InputFieldTemplateProperty = DockedSearchBar.InputFieldTemplateProperty.AddOwner<ExpandedDockedSearchBar>();
    public static readonly StyledProperty<Color> DividerColorProperty = DockedSearchBar.DividerColorProperty.AddOwner<ExpandedDockedSearchBar>();
    public static readonly StyledProperty<double> TonalElevationProperty = MaterialSurface.TonalElevationProperty.AddOwner<ExpandedDockedSearchBar>();
    public static readonly StyledProperty<double> ShadowElevationProperty = MaterialSurface.ShadowElevationProperty.AddOwner<ExpandedDockedSearchBar>();
    public static readonly StyledProperty<bool> DismissOnPointerOutsideProperty = Dialog.DismissOnPointerOutsideProperty.AddOwner<ExpandedDockedSearchBar>();
    public static readonly StyledProperty<bool> IsPopupFocusableProperty =
        DropdownMenuPopup.IsPopupFocusableProperty.AddOwner<ExpandedDockedSearchBar>();
    /// <summary>Whether the docked popup receives keyboard input. Defaults to true.</summary>
    public bool IsPopupFocusable { get => GetValue(IsPopupFocusableProperty); set => SetValue(IsPopupFocusableProperty, value); }
    public static readonly StyledProperty<bool?> ConsumePointerInputOutsideProperty =
        DropdownMenuPopup.ConsumePointerInputOutsideProperty.AddOwner<ExpandedDockedSearchBar>();
    /// <summary>Whether a docked popup intercepts pointer input outside its bounds.
    /// Null follows IsPopupFocusable.</summary>
    public bool? ConsumePointerInputOutside
    {
        get => GetValue(ConsumePointerInputOutsideProperty);
        set => SetValue(ConsumePointerInputOutsideProperty, value);
    }
    public static readonly StyledProperty<bool> UsePlatformInsetsProperty =
        DropdownMenuPopup.UsePlatformInsetsProperty.AddOwner<ExpandedDockedSearchBar>();
    /// <summary>Respect system bars for docked popups and the default full-screen WindowInsets.</summary>
    public bool UsePlatformInsets { get => GetValue(UsePlatformInsetsProperty); set => SetValue(UsePlatformInsetsProperty, value); }
    public static readonly StyledProperty<bool> UseSoftwareKeyboardInsetProperty =
        Dialog.UseSoftwareKeyboardInsetProperty.AddOwner<ExpandedDockedSearchBar>();
    /// <summary>Reserve keyboard space outside the docked surface or inside the default full-screen safe area.</summary>
    public bool UseSoftwareKeyboardInset { get => GetValue(UseSoftwareKeyboardInsetProperty); set => SetValue(UseSoftwareKeyboardInsetProperty, value); }
    public static readonly StyledProperty<bool> UsePlatformDefaultWidthProperty =
        DropdownMenuPopup.UsePlatformDefaultWidthProperty.AddOwner<ExpandedDockedSearchBar>();
    /// <summary>Limits a docked popup to the desktop width selected for the window's shortest side.</summary>
    public bool UsePlatformDefaultWidth { get => GetValue(UsePlatformDefaultWidthProperty); set => SetValue(UsePlatformDefaultWidthProperty, value); }
    public static readonly StyledProperty<bool> ClippingEnabledProperty =
        AvaloniaProperty.Register<ExpandedDockedSearchBar, bool>(nameof(ClippingEnabled));
    /// <summary>Moves a docked popup inside the client area when it would extend beyond an edge.
    /// With a visible scrim the popup already covers the client area.</summary>
    public bool ClippingEnabled { get => GetValue(ClippingEnabledProperty); set => SetValue(ClippingEnabledProperty, value); }
    public static readonly DirectProperty<ExpandedDockedSearchBar, bool> IsPresentedProperty = AvaloniaProperty.RegisterDirect<ExpandedDockedSearchBar, bool>(nameof(IsPresented), bar => bar.IsPresented);
    internal static readonly StyledProperty<MotionSpring?> ExpandAnimationProperty = SearchBar.ExpandAnimationProperty.AddOwner<ExpandedDockedSearchBar>();
    internal static readonly StyledProperty<MotionSpring?> CollapseAnimationProperty = SearchBar.CollapseAnimationProperty.AddOwner<ExpandedDockedSearchBar>();
    internal static readonly StyledProperty<MotionSpring?> ContainedAnimationProperty = SearchBar.ContainedAnimationProperty.AddOwner<ExpandedDockedSearchBar>();
    internal static readonly StyledProperty<MotionSpring?> GapExpandAnimationProperty = SearchBar.GapExpandAnimationProperty.AddOwner<ExpandedDockedSearchBar>();
    internal static readonly StyledProperty<MotionSpring?> GapCollapseAnimationProperty = SearchBar.GapCollapseAnimationProperty.AddOwner<ExpandedDockedSearchBar>();
    internal MotionSpring? GapExpandAnimation { get => GetValue(GapExpandAnimationProperty); set => SetValue(GapExpandAnimationProperty, value); }
    internal MotionSpring? GapCollapseAnimation { get => GetValue(GapCollapseAnimationProperty); set => SetValue(GapCollapseAnimationProperty, value); }
    internal MotionSpring? ContainedAnimation { get => GetValue(ContainedAnimationProperty); set => SetValue(ContainedAnimationProperty, value); }
    internal MotionSpring? ExpandAnimation { get => GetValue(ExpandAnimationProperty); set => SetValue(ExpandAnimationProperty, value); }
    internal MotionSpring? CollapseAnimation { get => GetValue(CollapseAnimationProperty); set => SetValue(CollapseAnimationProperty, value); }
    public SearchBarState? State { get => GetValue(StateProperty); set => SetValue(StateProperty, value); }
    public object? InputField { get => GetValue(InputFieldProperty); set => SetValue(InputFieldProperty, value); }
    public IDataTemplate? InputFieldTemplate { get => GetValue(InputFieldTemplateProperty); set => SetValue(InputFieldTemplateProperty, value); }
    public Color DividerColor { get => GetValue(DividerColorProperty); set => SetValue(DividerColorProperty, value); }
    public double TonalElevation { get => GetValue(TonalElevationProperty); set => SetValue(TonalElevationProperty, value); }
    public double ShadowElevation { get => GetValue(ShadowElevationProperty); set => SetValue(ShadowElevationProperty, value); }
    /// <summary>Whether a press outside the popup bounds requests collapse. A gap variant's clickable scrim is inside the popup and remains independent.</summary>
    public bool DismissOnPointerOutside { get => GetValue(DismissOnPointerOutsideProperty); set => SetValue(DismissOnPointerOutsideProperty, value); }
    public bool IsPresented { get => _isPresented; private set => SetAndRaise(IsPresentedProperty, ref _isPresented, value); }
    private bool _isPresented;
    private IDisposable? _placementCommit;
    private Border? _keyboardPadding;
    private PlatformWindowInsets? _insets;
    private bool _usePlatformInsets, _useKeyboardInset;
    private CancellationTokenSource? _presentationLifetime;
    private protected Popup Popup { get; } = new() { ShouldUseOverlayLayer = true, WindowManagerAddShadowHint = false };
    private Grid? _root;
    private SearchBarPopupPresenter? _presenter;
    private ExpandedSearchBarLayout? _layout;
    private ContentPresenter? _input;
    private ContentPresenter? _results;
    private MaterialSurface? _surface;
    private SearchBarState? _activeState;
    private TopLevel? _topLevel;
    private SearchBarInputField? _retainedInput;
    internal Control? Presentation => _surface;
    internal Control? PresentationLayout => (Control?)_keyboardPadding ?? _layout;

    static ExpandedDockedSearchBar()
    {
        TemplateProperty.OverrideDefaultValue<ExpandedDockedSearchBar>(null);
        HorizontalContentAlignmentProperty.OverrideDefaultValue<ExpandedDockedSearchBar>(HorizontalAlignment.Stretch);
        VerticalContentAlignmentProperty.OverrideDefaultValue<ExpandedDockedSearchBar>(VerticalAlignment.Top);
    }
    public ExpandedDockedSearchBar() => LogicalChildren.Add(Popup);
    protected override Type StyleKeyOverride => typeof(ExpandedDockedSearchBar);
    protected override AutomationPeer OnCreateAutomationPeer() => new DeclarationPeer(this);
    private sealed class DeclarationPeer(Control owner) : ControlAutomationPeer(owner)
    {
        // The overlay host exposes the presented controls. The zero-size declaration
        // must not expose PopupAutomationPeer's second route to that same host.
        protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() => [];
        protected override bool IsControlElementCore() => false;
        protected override bool IsContentElementCore() => false;
    }
    protected override Size MeasureCore(Size availableSize) { ApplyTemplate(); return default; }
    protected override bool RegisterContentPresenter(ContentPresenter presenter) => presenter.Name == "PART_InputField" || base.RegisterContentPresenter(presenter);
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_presenter is not null)
        {
            _presenter.Close(true);
            _presenter.DismissRequested -= OnDismiss;
            _presenter.OutsidePressed -= OnOutsidePressed;
            _presenter.ScrimInvoked -= OnScrimInvoked;
            _presenter.Closed -= OnClosed;
        }
        _root?.Children.Remove(Popup);
        base.OnApplyTemplate(e);
        _root = e.NameScope.Find<Grid>("PART_Root");
        _presenter = e.NameScope.Find<SearchBarPopupPresenter>("PART_Presentation");
        _presenter?.SetScrimButton(e.NameScope.Find<SearchBarScrimButton>("PART_Scrim"), e.NameScope.Find<SearchBarPopupPositioner>("PART_Positioner"));
        _keyboardPadding = e.NameScope.Find<Border>("PART_KeyboardPadding");
        _layout = e.NameScope.Find<ExpandedSearchBarLayout>("PART_Layout");
        _input = e.NameScope.Find<ContentPresenter>("PART_InputField");
        _results = e.NameScope.Find<ContentPresenter>("PART_ContentPresenter");
        _surface = e.NameScope.Find<MaterialSurface>("PART_Surface");
        if (_presenter is not null)
        {
            _root?.Children.Remove(_presenter);
            _presenter.DismissRequested += OnDismiss;
            _presenter.OutsidePressed += OnOutsidePressed;
            _presenter.ScrimInvoked += OnScrimInvoked;
            _presenter.Closed += OnClosed;
        }
        _root?.Children.Add(Popup);
        UpdatePresentation();
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null) _topLevel.PropertyChanged += WindowChanged;
        AttachState();
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DetachState(); _presenter?.Close(true);
        if (_topLevel is not null)
        {
            _topLevel.PropertyChanged -= WindowChanged;
            _topLevel.LayoutUpdated -= WindowArranged;
        }
        _topLevel = null;
        base.OnDetachedFromVisualTree(e);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if ((change.Property == ClippingEnabledProperty || change.Property == UsePlatformDefaultWidthProperty ||
             change.Property == ConsumePointerInputOutsideProperty || change.Property == UsePlatformInsetsProperty ||
             change.Property == UseSoftwareKeyboardInsetProperty || change.Property == IsPopupFocusableProperty) && _insets is not null)
            _placementCommit ??= AnimationScope.Get(this).ScheduleFrameCommit(ApplyPopupProperties);
        if (change.Property == FlowDirectionProperty && _insets is not null) ApplyInsets();
        if (change.Property == InputFieldProperty)
        {
            if (change.OldValue is ILogical old) LogicalChildren.Remove(old);
            if (change.NewValue is ILogical next) LogicalChildren.Add(next);
        }
        if (change.Property == StateProperty && this.IsAttachedToVisualTree())
        {
            DetachState(); _presenter?.Close(true); AttachState();
        }
    }
    private void ScopeChanged(object? sender, AnimationScopeChangedEventArgs e)
    {
        if (_placementCommit is null || e.NewScope is not { } scope) return;
        _placementCommit.Dispose();
        _placementCommit = scope.ScheduleFrameCommit(ApplyPopupProperties);
    }

    private void ApplyPopupProperties()
    {
        _placementCommit = null;
        _usePlatformInsets = UsePlatformInsets;
        _useKeyboardInset = UseSoftwareKeyboardInset;
        ApplyInsets();
        if (this is ExpandedFullScreenSearchBar) return;
        var focusable = IsPopupFocusable;
        _presenter!.SetPopupConstraints(ClippingEnabled, UsePlatformDefaultWidth, ConsumePointerInputOutside ?? focusable);
        if (_presenter.CapturesFocus == focusable) return;
        if (focusable && _presenter.IsPresented) RetainAnchorFocus();
        _presenter.SetFocusCapture(focusable);
        if (!focusable) ReleaseAnchorFocus();
        else if (_presenter.IsFocused) FocusInput();
    }

    private void ApplyInsets() => ApplyInsets(_insets, _usePlatformInsets, _useKeyboardInset);

    internal virtual void ApplyInsets(PlatformWindowInsets? source, bool useBars, bool useKeyboard)
    {
        if (source is null)
        {
            MaterialWindowInsets.SetSceneInsets(this, null);
            return;
        }
        // Popup.skiko.kt reserves system bars on the layer. SearchBar.kt
        // separately applies imePadding to the outside of its Surface.
        var bars = source.Read(useBars);
        var keyboard = source.Read(usePlatformInsets: false, useSoftwareKeyboardInset: useKeyboard);
        _presenter!.SetInsets(bars);
        if (_keyboardPadding is not null)
            _keyboardPadding.Padding = FlowDirection == FlowDirection.RightToLeft
                ? new Thickness(keyboard.Right, keyboard.Top, keyboard.Left, keyboard.Bottom) : keyboard;
        MaterialWindowInsets.SetSceneInsets(this, bars + keyboard);
    }

    private void AttachState()
    {
        _activeState = State;
        if (_activeState is not null)
        {
            if (this is ExpandedFullScreenSearchBar) _activeState.MarkFullScreen();
            _activeState.Attach(this);
            _activeState.PropertyChanged += StateChanged;
            _activeState.LayoutChanged += LayoutChanged;
            _activeState.ContentProgressChanged += ContentProgressChanged;
        }
        UpdatePresentation();
    }
    private void DetachState()
    {
        if (_activeState is null) return;
        _activeState.PropertyChanged -= StateChanged; _activeState.LayoutChanged -= LayoutChanged;
        _activeState.ContentProgressChanged -= ContentProgressChanged;
        _activeState.Detach(this); _activeState = null;
    }
    private void StateChanged(object? sender, AvaloniaPropertyChangedEventArgs e) => UpdatePresentation();
    private void ContentProgressChanged(object? sender, EventArgs e)
    {
        if (_presenter is not null && _activeState is not null) UpdateVariant(_presenter, _activeState);
    }
    private void LayoutChanged(object? sender, EventArgs e) => UpdateGeometry();
    private void WindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != TopLevel.ClientSizeProperty || _topLevel is null) return;
        UpdateGeometry();
        // ClientSize changes before the anchor is arranged against the new constraints.
        _topLevel.LayoutUpdated -= WindowArranged;
        _topLevel.LayoutUpdated += WindowArranged;
    }
    private void WindowArranged(object? sender, EventArgs e)
    {
        if (_topLevel is null) return;
        _topLevel.LayoutUpdated -= WindowArranged;
        UpdateGeometry();
    }
    private void OnDismiss(object? sender, DismissRequestedEventArgs e)
    {
        if (AllowsDismissal(e.Reason)) OnScrimInvoked(sender, EventArgs.Empty);
    }
    // DockedSearchBarLayoutImpl owns an unconditional BackHandler even when the enclosing
    // PopupProperties disable its own back handler. Full-screen Dialog has no such handler.
    private protected virtual bool AllowsDismissal(DismissReason reason) => reason is DismissReason.Escape or DismissReason.Back ||
        reason == DismissReason.PointerOutside && DismissOnPointerOutside;
    private void OnOutsidePressed(object? sender, EventArgs e)
    {
        if (DismissOnPointerOutside) OnScrimInvoked(sender, e);
    }
    private void OnScrimInvoked(object? sender, EventArgs e)
    {
        if (_activeState is { } state && _presentationLifetime is { } lifetime) _ = state.AnimateToCollapsedAsync(lifetime.Token);
    }
    private void OnClosed(object? sender, EventArgs e)
    {
        // ModalPresenter has restored native focus before this callback. Core's parent
        // scene never lost its FocusInteraction while the popup owned keyboard input.
        ReleaseAnchorFocus();
        var lifetime = _presentationLifetime; _presentationLifetime = null;
        if (_insets is not null)
        {
            AnimationScope.RemoveScopeChangedHandler(this, ScopeChanged);
            _placementCommit?.Dispose();
            _placementCommit = null;
            _insets.Dispose();
            _insets = null;
            ApplyInsets();
        }
        IsPresented = false;
        _input?.UpdateChild(); _results?.UpdateChild();
        // Upstream dismissal is launched from the popup composition. Reaching the .02
        // threshold removes that composition and cancels its unfinished state animation.
        lifetime?.Cancel(); lifetime?.Dispose();
    }
    internal virtual void UpdateVariant(SearchBarPopupPresenter presenter, SearchBarState state) { }
    internal void UpdatePresentation()
    {
        if (_presenter is null || _topLevel is null) return;
        if (_activeState?.CurrentValue != SearchBarValue.Expanded) { _presenter.Close(true); return; }
        if (!_presenter.IsPresented && OverlayMount.DeferNestedOpen(this, UpdatePresentation)) return;
        UpdateGeometry();
        UpdateVariant(_presenter, _activeState);
        if (!_presenter.IsPresented)
        {
            _presentationLifetime = new CancellationTokenSource();
            IsPresented = true;
            _insets = new PlatformWindowInsets(_topLevel, ApplyInsets, observeKeyboard: true);
            AnimationScope.AddScopeChangedHandler(this, ScopeChanged);
            ApplyPopupProperties();
            if (_presenter.CapturesFocus) RetainAnchorFocus();
            _presenter.IsVisible = true;
            _presenter.Open(Popup, this, false);
            if (_presenter.CapturesFocus) FocusInput();
        }
    }

    private void RetainAnchorFocus()
    {
        if (_topLevel?.FocusManager?.GetFocusedElement() is SearchBarInputField focused
            && ReferenceEquals(focused.State, _activeState))
        {
            _retainedInput = focused;
            focused.SetValue(TextFieldThemeDefaults.RetainPopupFocusProperty, true);
        }
    }

    private void ReleaseAnchorFocus()
    {
        _retainedInput?.ClearValue(TextFieldThemeDefaults.RetainPopupFocusProperty);
        _retainedInput = null;
    }

    private void FocusInput()
    {
        // Request only on activation, never on later progress updates.
        Control? FindInput() => _input?.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(c => c.Focusable && c.IsEffectivelyEnabled && c.IsEffectivelyVisible);
        if (FindInput()?.Focus() == true) return;
        var lifetime = _presentationLifetime;
        Dispatcher.UIThread.Post(() =>
        {
            if (IsPresented && ReferenceEquals(lifetime, _presentationLifetime) && _presenter?.CapturesFocus == true)
                FindInput()?.Focus();
        });
    }

    private void UpdateGeometry()
    {
        if (_presenter is null || _layout is null || _topLevel is null) return;
        Rect? bounds = null;
        if (_activeState?.CollapsedBar is { } bar && bar.IsAttachedToVisualTree())
        {
            var origin = bar.PhysicalOriginIn(_topLevel);
            if (origin is { } point) bounds = new Rect(point, bar.Bounds.Size);
        }
        _presenter.SetAnchor(_layout is FullScreenSearchBarLayout ? default : bounds?.Position ?? default);
        _layout.SetInputs(bounds, _topLevel.ClientSize, _activeState?.RawProgress ?? 0);
    }
}
