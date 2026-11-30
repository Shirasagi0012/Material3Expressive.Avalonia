using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation.Input;

// Fixed Core NodeCoordinator.distanceInMinimumTouchTarget and HitTestResult prefer
// a direct hit, then the nearest visible rectangle, with frontmost first on a tie.
// Participating buttons supply their existing reserved box through ICustomHitTest.
internal sealed class ReservedTouchTarget : IObserver<RawInputEventArgs>
{
    private static readonly ConditionalWeakTable<TopLevel, ReservedTouchTarget> Roots = new();
    private readonly TopLevel _root;
    private readonly Visual _renderRoot;
    private readonly Dictionary<Button, Visual> _targets = [];
    private readonly IDisposable? _subscription;
    internal bool Testing { get; private set; }

    private ReservedTouchTarget(TopLevel root)
    {
        _root = root;
        _renderRoot = root.GetSelfAndVisualAncestors().Last();
        if (InputManager(root) is { } manager)
            _subscription = PreProcess(manager).Subscribe(this);
    }

    internal static ReservedTouchTarget Register(TopLevel root, Button button, Visual surface)
    {
        var targets = Roots.GetValue(root, static window => new(window));
        targets._targets[button] = surface;
        return targets;
    }

    internal void Remove(Button button)
    {
        _targets.Remove(button);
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
        if (direct is Visual hit && hit.GetSelfAndVisualAncestors().OfType<Button>().Any()) return;
        var point = GetPosition(touch);
        if (!_targets.Keys.Any(button => inputRoot.TranslatePoint(point, button) is { } local &&
                new Rect(button.Bounds.Size).Contains(local))) return;

        // Reuse the renderer's z order, ancestor clips and visibility. The first
        // ordinary painted element occludes any remaining candidates.
        Button? nearest = null;
        var best = double.PositiveInfinity;
        Testing = true;
        try
        {
            foreach (var candidate in inputRoot.GetInputElementsAt(point, enabledElementsOnly: false))
            {
                if (candidate == direct) break;
                if (candidate is not Button button || !_targets.TryGetValue(button, out var surface) ||
                    !button.IsEffectivelyEnabled || inputRoot.TranslatePoint(point, surface) is not { } p) continue;
                var dx = p.X - Math.Clamp(p.X, 0, surface.Bounds.Width);
                var dy = p.Y - Math.Clamp(p.Y, 0, surface.Bounds.Height);
                var distance = dx * dx + dy * dy;
                if (distance >= best) continue;
                nearest = button;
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
