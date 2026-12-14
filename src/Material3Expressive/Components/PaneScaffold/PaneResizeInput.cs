// DragToResizeState.kt: draggable followed by clickToResize. Apache-2.0.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Foundation.Input;

namespace Material3Expressive.Components;

internal sealed class PaneResizeInput : Decorator
{
    private readonly DragToResizeState _state;
    private readonly MaterialSurface? _indication;
    private readonly Grid? _handle;
    private IPointer? _pointer;
    private float _down, _last;
    private bool _dragging, _clickable;

    public PaneResizeInput(DragToResizeState state, bool indication)
    {
        _state = state;
        Focusable = true;
        if (indication)
        {
            _handle = new Grid();
            _indication = new MaterialSurface { Background = Brushes.Transparent, ApplyTonalElevation = false,
                Child = _handle, [!MaterialSurface.StateLayerBrushProperty] = this[!Avalonia.Controls.Documents.TextElement.ForegroundProperty] };
            AutomationProperties.SetAccessibilityView(_indication, AccessibilityView.Raw);
            _indication.AttachedToVisualTree += (_, _) => _indication.ConnectInteraction(this);
            Child = _indication;
        }
        AddHandler(PointerPressedEvent, Pressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, Moved, RoutingStrategies.Tunnel, true);
        AddHandler(PointerReleasedEvent, Released, RoutingStrategies.Bubble, true);
    }

    public void SetContent(Control? content)
    {
        if (_handle is null) Child = content;
        else if (content is not null) _handle.Children.Add(content);
    }
    public void ClearContent()
    {
        if (_handle is null) Child = null;
        else _handle.Children.Clear();
    }
    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        base.Render(context);
    }
    private float Position(PointerEventArgs e)
    {
        var pos = e.GetPosition(TopLevel.GetTopLevel(this));
        return (float)((_state.Horizontal ? pos.X : pos.Y) * LayoutHelper.GetLayoutScale(this));
    }
    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        if (_pointer != null || !IsEffectivelyEnabled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _pointer = e.Pointer;
        _down = _last = Position(e);
        _dragging = false;
        _clickable = true;
    }
    private void Moved(object? sender, PointerEventArgs e)
    {
        if (_pointer != e.Pointer) return;
        var position = Position(e);
        if (!_dragging)
        {
            _clickable &= new Rect(Bounds.Size).Contains(e.GetPosition(this));
            if (!PointerSlop.TryCross(e.Pointer.Type, position - _down, out var slop, LayoutHelper.GetLayoutScale(this))) return;
            _dragging = true;
            _last = _down + (float)slop;
            e.Pointer.Capture(this);
        }
        _state.DispatchRawDelta(position - _last);
        _last = position;
        e.Handled = true;
    }
    private void Released(object? sender, PointerReleasedEventArgs e)
    {
        if (_pointer != e.Pointer) return;
        var click = !_dragging && _clickable && !e.Handled && new Rect(Bounds.Size).Contains(e.GetPosition(this));
        e.Handled |= _dragging || click;
        _pointer = null;
        if (e.Pointer.Captured == this) e.Pointer.Capture(null);
        if (click) _ = _state.CycleAsync();
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        if (e.Source == this && _pointer == e.Pointer) _pointer = null;
        base.OnPointerCaptureLost(e);
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        var pointer = _pointer;
        _pointer = null;
        if (pointer?.Captured == this) pointer.Capture(null);
        base.OnDetachedFromVisualTree(e);
    }
    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (!e.Handled && e.Source == this && e.Key is Key.Enter or Key.Space)
        {
            e.Handled = true;
            _ = _state.CycleAsync();
        }
        base.OnKeyUp(e);
    }
    protected override AutomationPeer OnCreateAutomationPeer() => new ResizePeer(this);
    private sealed class ResizePeer(PaneResizeInput owner) : ControlAutomationPeer(owner), IInvokeProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Thumb;
        protected override string? GetItemStatusCore() => ThreePaneScaffold.Strings.Get("DragToResize" +
            (owner._state.CurrentMode switch { PaneResizeMode.Expanded => "Expanded", PaneResizeMode.Collapsed => "Collapsed", _ => "PartiallyExpanded" }) + "StateDescription");
        protected override string? GetHelpTextCore() => ThreePaneScaffold.Strings.Get("DragToResizeClickTo" +
            (owner._state.NextMode switch { PaneResizeMode.Expanded => "Expand", PaneResizeMode.Collapsed => "Collapse", _ => "PartiallyExpand" }) + "Description");
        protected override object? GetProviderCore(Type type) => type == typeof(IInvokeProvider) ? this : base.GetProviderCore(type);
        public void Invoke() { if (owner.IsEffectivelyEnabled && owner.IsEffectivelyVisible) _ = owner._state.CycleAsync(); }
    }
}
