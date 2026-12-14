using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Overlays;

/// <summary>Per-popup modal input and focus scope. Contains no component state or animation.</summary>
internal class ModalPresenter : Panel
{
    private Popup? _popup;
    private Control? _layer;
    private TopLevel? _topLevel;
    private IInputElement? _previousFocus;
    private Control? _lastFocus;
    private bool _redirecting;
    private bool _escapeDown;
    internal bool EscapeOnKeyDown { get; init; }
    private bool _restoreFocus = true;
    internal bool CapturesFocus { get; private set; } = true;

    internal event EventHandler<DismissRequestedEventArgs>? DismissRequested;
    internal event EventHandler<RoutedEventArgs>? ChildBackRequested;
    internal event EventHandler? Closed;
    internal bool IsPresented => _popup?.IsOpen == true;

    public ModalPresenter()
    {
        Focusable = true;
        FocusAdorner = null;
        Background = Brushes.Transparent;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        AddHandler(KeyDownEvent, OnModalKeyDown, RoutingStrategies.Bubble, true);
        AddHandler(KeyUpEvent, OnModalKeyUp, RoutingStrategies.Bubble, true);
    }

    // CanvasLayersComposeScene keeps keyboard ownership separate from the
    // outside-pointer policy and from handlers registered for navigation.
    internal void SetFocusCapture(bool capture)
    {
        if (CapturesFocus == capture) return;
        var manager = _topLevel?.FocusManager;
        var current = manager?.GetFocusedElement();
        CapturesFocus = capture;
        Focusable = capture;
        KeyboardNavigation.SetTabNavigation(this, capture ? KeyboardNavigationMode.Cycle : KeyboardNavigationMode.None);
        if (_topLevel is null || _popup is null) return;
        _popup.TakesFocusFromNativeControl = capture;
        if (capture)
        {
            _previousFocus = current;
            RestoreActiveModalFocus();
        }
        else
        {
            _escapeDown = false;
            if (current is Visual focused && ContainsFocus(focused))
            {
                if (!RestorePreviousFocus()) manager?.Focus(null);
            }
            else _previousFocus = null;
        }
    }

    protected override void OnGettingFocus(FocusChangingEventArgs e)
    {
        if (!CapturesFocus && IsDirectInput(e.NewFocusedElement)) e.TryCancel();
        base.OnGettingFocus(e);
    }

    internal void Open(Popup popup, Control owner, bool focusContent)
    {
        if (_popup is not null) return;
        _topLevel = TopLevel.GetTopLevel(owner) ?? throw new InvalidOperationException("A modal must have an attached owner.");
        _previousFocus = CapturesFocus ? _topLevel.FocusManager?.GetFocusedElement() : null;
        popup.TakesFocusFromNativeControl = CapturesFocus;
        _restoreFocus = true;
        _popup = popup;
        popup.ShouldUseOverlayLayer = true;
        popup.IsLightDismissEnabled = false;
        popup.PlacementTarget = owner;
        popup.Placement = PlacementMode.Custom;
        popup.CustomPopupPlacementCallback = PlaceAtClientOrigin;
        popup.Child = this;
        popup.Closed += OnPopupClosed;
        _topLevel.PropertyChanged += OnTopLevelPropertyChanged;
        _topLevel.AddHandler(GotFocusEvent, OnTopLevelGotFocus, RoutingStrategies.Bubble, true);
        _topLevel.BackRequested += OnBackRequested;
        Resize();
        popup.Open();
        UpdateLayout();
        if (!CapturesFocus) return;
        FocusInitialContent();
        // Initial IsOpen can mount during Window.Show's layout, before the window accepts focus.
        Dispatcher.UIThread.Post(() =>
        {
            if (IsActiveModal(forKeyboard: true) && (_topLevel?.FocusManager?.GetFocusedElement() is not Visual focused || !ContainsFocus(focused)))
                FocusInitialContent();
        });

        void FocusInitialContent()
        {
            if (focusContent && FocusManager.FindFirstFocusableElement(this) is { } first && first != this)
                first.Focus();
            else Focus();
        }
    }

    private void PlaceAtClientOrigin(CustomPopupPlacement placement)
    {
        // Custom placement already uses TopLevel coordinates, not target-local coordinates.
        // Keep the physical client origin while inheriting RTL for content layout.
        placement.AnchorRectangle = new Rect(0, 0, 1, 1);
        // Avalonia mirrors anchor/gravity after invoking this callback.
        var rtl = _popup!.FlowDirection == FlowDirection.RightToLeft;
        placement.Anchor = rtl ? PopupAnchor.TopRight : PopupAnchor.TopLeft;
        placement.Gravity = rtl ? PopupGravity.BottomLeft : PopupGravity.BottomRight;
        placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.None;
    }

    private void Resize()
    {
        if (_popup is null || _topLevel is null) return;
        _popup.Width = _topLevel.ClientSize.Width;
        _popup.Height = _topLevel.ClientSize.Height;
    }

    private void OnTopLevelPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TopLevel.ClientSizeProperty) Resize();
        // IsActive is published after WindowBase restores the Window focus scope.
        if (e.Property == WindowBase.IsActiveProperty && e.NewValue is true) RestoreActiveModalFocus();
    }

    internal void Close(bool restoreFocus)
    {
        _restoreFocus = restoreFocus;
        _popup?.Close();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _layer = this.FindAncestorOfType<OverlayPopupHost>()?.GetVisualParent() as Control;
        if (_layer is not null) _layer.DetachedFromLogicalTree += OnLayerDetached;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_layer is not null) _layer.DetachedFromLogicalTree -= OnLayerDetached;
        _layer = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLayerDetached(object? sender, LogicalTreeAttachmentEventArgs e)
    {
        // TopLevel detaches the overlay layer before the declaring controls.
        // Close while the layer can still remove nested hosts from its live list.
        if (ReferenceEquals(sender, _layer)) Close(restoreFocus: false);
    }

    private void OnPopupClosed(object? sender, EventArgs e)
    {
        var popup = _popup!;
        var topLevel = _topLevel!;
        popup.Closed -= OnPopupClosed;
        topLevel.PropertyChanged -= OnTopLevelPropertyChanged;
        topLevel.RemoveHandler(GotFocusEvent, OnTopLevelGotFocus);
        topLevel.BackRequested -= OnBackRequested;
        _popup = null;
        _topLevel = null;
        popup.Child = null;
        popup.CustomPopupPlacementCallback = null;
        popup.PlacementTarget = null;
        _lastFocus = null;
        _escapeDown = false;
        // A later modal may own focus. Never steal it when an older sibling is closed.
        if (_restoreFocus && (topLevel.FocusManager?.GetFocusedElement() is not Visual focused
                || !focused.IsAttachedToVisualTree() || focused == this || this.IsVisualAncestorOf(focused)))
            RestorePreviousFocus();
        else _previousFocus = null;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    private bool RestorePreviousFocus()
    {
        var target = _previousFocus;
        _previousFocus = null;
        return target is Control { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } previous &&
               previous.IsAttachedToVisualTree() && previous.Focus();
    }

    // The actual host order is the source of truth; no global registry or competing focus stacks.
    protected bool IsActiveModal(bool forKeyboard = false)
    {
        if (!IsPresented || forKeyboard && !CapturesFocus) return false;
        var host = this.GetVisualAncestors().OfType<OverlayPopupHost>().FirstOrDefault();
        var layer = host?.GetVisualParent();
        return layer?.GetVisualChildren().OrderBy(v => v.ZIndex)
            .OfType<OverlayPopupHost>()
            .SelectMany(h => h.GetVisualDescendants().OfType<ModalPresenter>())
            .LastOrDefault(m => m.IsPresented && (!forKeyboard || m.CapturesFocus)) == this;
    }

    private bool ContainsFocus(Visual visual)
    {
        // Child popups are visual siblings, but their placement target belongs to this modal.
        var visited = new HashSet<Visual>();
        while (visited.Add(visual))
        {
            if (visual == this || this.IsVisualAncestorOf(visual)) return true;
            var host = visual.GetSelfAndVisualAncestors().OfType<OverlayPopupHost>().FirstOrDefault();
            if (host?.Parent is not Popup { PlacementTarget: { } target }) return false;
            visual = target;
        }
        return false;
    }

    private void OnTopLevelGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (_redirecting || !IsActiveModal(forKeyboard: true) || e.Source is not Visual visual) return;
        if (ContainsFocus(visual))
        {
            _lastFocus = visual as Control;
            return;
        }
        _redirecting = true;
        try
        {
            if (_lastFocus is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } last
                && last.IsAttachedToVisualTree() && ContainsFocus(last)) last.Focus();
            else Focus();
        }
        finally { _redirecting = false; }
    }

    private void RestoreActiveModalFocus()
    {
        // Window activation restores the Window's focus scope, which can clear an overlay's
        // focus. Re-enter only the top modal, retaining its last valid child when possible.
        if (!IsActiveModal(forKeyboard: true) || _topLevel?.FocusManager?.GetFocusedElement() is Visual focused && ContainsFocus(focused)) return;
        if (_lastFocus is { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } last && last.IsAttachedToVisualTree()) last.Focus();
        else Focus();
    }

    protected void RequestDismissal(DismissReason reason) => DismissRequested?.Invoke(this, new(reason));

    private void OnModalKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.Handled && e.Key == Key.Tab && IsActiveModal(forKeyboard: true) && IsDirectInput(e.Source))
        {
            _topLevel?.FocusManager?.TryMoveFocus(e.KeyModifiers.HasFlag(KeyModifiers.Shift)
                ? NavigationDirection.Previous : NavigationDirection.Next);
            e.Handled = true;
        }
        // A handled IME key-down must not become an Escape dismissal on key-up.
        if (e.Key == Key.Escape)
        {
            _escapeDown = !e.Handled && IsActiveModal() && IsDirectInput(e.Source);
            if (EscapeOnKeyDown && _escapeDown)
            {
                _escapeDown = false;
                e.Handled = true;
                RequestDismissal(DismissReason.Escape);
            }
        }
    }

    private void OnModalKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        var eligible = _escapeDown;
        _escapeDown = false;
        if (!e.Handled && eligible && IsActiveModal() && IsDirectInput(e.Source))
        {
            e.Handled = true;
            RequestDismissal(DismissReason.Escape);
        }
    }

    private bool IsDirectInput(object? source) => source is Visual v && (v == this || this.IsVisualAncestorOf(v));

    private void OnBackRequested(object? sender, RoutedEventArgs e)
    {
        if (e.Handled || !IsActiveModal()) return;
        // TopLevel raises BackRequested on the window, outside the child's input route.
        ChildBackRequested?.Invoke(this, e);
        // A focusable menu above the modal has its own window handler, even
        // when dismissal is disabled. Let it consume the event exactly once.
        if (e.Handled || OverlayBack.HasPriorityOver(this)) return;
        e.Handled = true;
        RequestDismissal(DismissReason.Back);
    }
}
