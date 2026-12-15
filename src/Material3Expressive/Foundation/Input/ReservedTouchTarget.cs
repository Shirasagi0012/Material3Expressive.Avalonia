using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Input;

// Fixed Core NodeCoordinator.distanceInMinimumTouchTarget and HitTestResult prefer
// a direct hit, then the nearest visible rectangle, with frontmost first on a tie.
// ICustomHitTest exposes the extra area only during this touch-only query.
// A reserved layout may use a smaller visual as its distance reference.
internal sealed class ReservedTouchTarget : IObserver<RawInputEventArgs>
{
    private static readonly ConditionalWeakTable<TopLevel, ReservedTouchTarget> Roots = new();
    private readonly TopLevel _root;
    private readonly Visual _renderRoot;
    private readonly Dictionary<Control, Visual> _targets = [];
    private readonly IDisposable? _subscription;
    internal bool Testing { get; private set; }

    private ReservedTouchTarget(TopLevel root)
    {
        _root = root;
        _renderRoot = root.GetSelfAndVisualAncestors().Last();
        if (InputManager(root) is { } manager)
            _subscription = PreProcess(manager).Subscribe(this);
    }

    // ViewConfiguration.minimumTouchTargetSize is independent of the optional
    // Material minimum layout size. Keep the inclusive edges for both down and move.
    internal static Rect TouchBounds(Size size) => new Rect(size).Inflate(
        new Thickness(Math.Max(0, (48 - size.Width) / 2), Math.Max(0, (48 - size.Height) / 2)));

    internal static ReservedTouchTarget Register(TopLevel root, Control target, Visual surface)
    {
        var targets = Roots.GetValue(root, static window => new(window));
        targets._targets[target] = surface;
        return targets;
    }

    internal void Remove(Control target)
    {
        _targets.Remove(target);
        if (_targets.Count != 0) return;
        _subscription?.Dispose();
        Roots.Remove(_root);
    }

    public void OnNext(RawInputEventArgs value)
    {
        if (value is not RawTouchEventArgs touch || GetEventType(touch) != RawPointerEventType.TouchBegin) return;
        var inputRoot = GetRootElement(GetRoot(touch));
        if (inputRoot != _renderRoot) return;

        var (direct, _) = GetHit(touch);
        var owner = (direct as Visual)?.GetSelfAndVisualAncestors().OfType<Control>()
            .FirstOrDefault(control => control is Button || control.Focusable || _targets.ContainsKey(control));
        if (owner is Button || owner is not null && _targets.ContainsKey(owner)) return;
        var point = GetPosition(touch);
        if (!_targets.Keys.Any(target => target.IsEffectivelyVisible && target.IsHitTestVisible &&
                inputRoot.TranslatePoint(point, target) is { } local && TouchBounds(target.Bounds.Size).Contains(local))) return;

        // Reuse the renderer's z order, ancestor clips and visibility. The first
        // ordinary painted element occludes any remaining candidates.
        Control? nearest = null;
        var best = double.PositiveInfinity;
        Testing = true;
        try
        {
            foreach (var candidate in inputRoot.GetInputElementsAt(point, enabledElementsOnly: false))
            {
                if (candidate == direct) break;
                if (candidate is not Control target || !_targets.TryGetValue(target, out var surface) ||
                    !target.IsEffectivelyEnabled || inputRoot.TranslatePoint(point, surface) is not { } p) continue;
                if (owner is not null && !owner.IsVisualAncestorOf(target)) continue;
                var dx = p.X - Math.Clamp(p.X, 0, surface.Bounds.Width);
                var dy = p.Y - Math.Clamp(p.Y, 0, surface.Bounds.Height);
                var distance = dx * dx + dy * dy;
                if (distance >= best) continue;
                nearest = target;
                best = distance;
            }
        }
        finally { Testing = false; }
        if (nearest is not null) SetHit(touch, (nearest, nearest));
    }

    public void OnCompleted() { }
    public void OnError(Exception error) => throw error;

    // Avalonia 12.1.5 computes the device-independent hit before PreProcess.
    // Changing just this raw touch's native target retains capture, routing and
    // cancellation, with no synthetic pointer or click events.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_inputManager")]
    private static extern ref IInputManager? InputManager(TopLevel root);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_PreProcess")]
    private static extern IObservable<RawInputEventArgs> PreProcess(IInputManager manager);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_RootElement")]
    private static extern InputElement GetRootElement(IInputRoot root);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Root")]
    private static extern IInputRoot GetRoot(RawInputEventArgs args);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Position")]
    private static extern Point GetPosition(RawPointerEventArgs args);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Type")]
    private static extern RawPointerEventType GetEventType(RawPointerEventArgs args);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_InputHitTestResult")]
    private static extern (IInputElement?, IInputElement?) GetHit(RawPointerEventArgs args);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_InputHitTestResult")]
    private static extern void SetHit(RawPointerEventArgs args, (IInputElement?, IInputElement?) hit);
}
