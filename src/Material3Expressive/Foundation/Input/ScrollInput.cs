// NonTouchScrollingLogic.kt and MouseWheelScrollingLogic.kt, fixed Core. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;

namespace Material3Expressive.Foundation.Input;

// The receiver owns event routing and queuing. The control owns the mutation
// (including its priority), consumption bounds and release policy.
internal sealed partial class ScrollInput
{
    private readonly Control _owner;
    private readonly bool _vertical;
    private readonly Func<float, bool> _canConsume;
    private readonly Func<NonTouchMotion, CancellationToken, Task> _scroll;
    private DifferentialVelocityTracker? _wheelVelocity;
    private NonTouchMotion? _active;
    private AnimationScope? _motion;

    internal ScrollInput(Control owner, bool vertical, Func<float, bool> canConsume,
        Func<NonTouchMotion, CancellationToken, Task> scroll)
    {
        _owner = owner;
        _vertical = vertical;
        _canConsume = canConsume;
        _scroll = scroll;
        owner.AddHandler(InputElement.PointerWheelChangedEvent, Wheel, RoutingStrategies.Tunnel | RoutingStrategies.Bubble);
        ListenForPan();
        owner.DetachedFromVisualTree += (_, _) =>
        {
            _motion = null; // The attachment ends automatically on detach.
            Cancel();
        };
    }

    // Receiving input, moving and settling belong to the same mount. The control
    // still decides which mutation wins and owns its operation cancellation.
    internal AnimationScope Motion => _motion ??= AnimationScope.CreateAttachment(_owner, "Scroll input");

    internal bool IsReceiving => _active is not null;
    private Orientation Axis => _vertical ? Orientation.Vertical : Orientation.Horizontal;
    // Scroll state measures forward movement. Nested scroll measures physical
    // movement of the content, so horizontal RTL is the one positive direction.
    private int Direction => !_vertical && _owner.FlowDirection == FlowDirection.RightToLeft ? 1 : -1;

    internal float Move(float delta, Func<float, float> consume, bool isUserInput = true)
    {
        var sign = Direction;
        return sign * MaterialScrollInput.DispatchScroll(_owner, Axis, sign * delta,
            available => sign * consume(sign * available), isUserInput);
    }

    // Fling behaviors return velocity left over, connections return consumption.
    internal async Task<float> ReleaseAsync(float velocity, Func<float, CancellationToken, Task<float>> fling,
        CancellationToken token)
    {
        var sign = Direction;
        var consumed = await MaterialScrollInput.DispatchFlingAsync(_owner, Axis, sign * velocity,
            async (available, ct) => available - sign * await fling(sign * available, ct), token);
        return velocity - sign * consumed;
    }

    internal Task? Cancel()
    {
        var active = _active;
        _active = null;
        if (active?.PanId is { } panId) _cancelledPan = panId;
        _wheelVelocity = null;
        active?.Cancellation.Cancel();
        return active?.Completion.Task;
    }

    private void Wheel(object? sender, PointerWheelEventArgs e)
    {
        // Once scrolling, claim Initial (tunnel) even at a boundary. Otherwise
        // descendants get the first chance to handle the event on Main (bubble).
        var wheeling = _active is { IsPan: false };
        if (e.Handled || (e.Route == RoutingStrategies.Tunnel) != wheeling || !_owner.IsEffectivelyEnabled) return;
        var settings = MaterialScrollInput.GetSettings(_owner, e);
        var density = (float)(TopLevel.GetTopLevel(_owner)?.RenderScaling ?? 1);
        var pixels = WheelDelta(e.Delta, _owner.Bounds.Size, density, _vertical, settings);
        if (!_vertical && _owner.FlowDirection == FlowDirection.RightToLeft) pixels = -pixels;
        if (pixels == 0 || !float.IsFinite(pixels) || !_canConsume(pixels))
        {
            e.Handled = wheeling;
            return;
        }
        e.Handled = true;
        var immediate = settings.ApplyImmediately(_vertical ? e.Delta.Y : e.Delta.X, OperatingSystem.IsWindows());
        Receive(new(pixels, e.Timestamp, immediate), density);
    }

    internal static float WheelDelta(Vector delta, Size bounds, float density, bool vertical, WheelScrollSettings settings)
    {
        float Scale(int length) => settings.ByPage ? length : OperatingSystem.IsMacOS() ? 10 * density
            : OperatingSystem.IsLinux() ? MathF.Sqrt(length) : length / 20f;
        var x = -(float)delta.X * Scale(MathUtils.DipToPx(bounds.Width, density)) * settings.Amount;
        var y = -(float)delta.Y * Scale(MathUtils.DipToPx(bounds.Height, density)) * settings.Amount;
        return DominantAxis(x, y, vertical);
    }

    private static float DominantAxis(float x, float y, bool vertical) =>
        MathF.Abs(y) >= MathF.Abs(x) ? vertical ? y : 0 : vertical ? 0 : x;

    private void Receive(NonTouchMotion.Sample sample, float density, int? panId = null)
    {
        if (_active is { } existing)
        {
            if (existing.PanId == panId) { existing.Enqueue(sample); return; }
            Cancel();
        }

        var root = Motion;
        var motion = new NonTouchMotion(density, panId.HasValue ? new() : _wheelVelocity ??= new(), root.Lifetime, panId);
        motion.Enqueue(sample);
        _active = motion;
        _ = root.Launch(async _ =>
        {
            var token = motion.Cancellation.Token;
            try
            {
                while (!token.IsCancellationRequested && _owner.IsAttachedToVisualTree() && motion.TryBegin())
                {
                    // A user mutation can be cancelled independently. Already
                    // accepted events must still be dispatched to the next one.
                    try { await _scroll(motion, token); }
                    catch (OperationCanceledException) { }
                }
            }
            finally
            {
                if (_active == motion) _active = null;
                motion.Cancellation.Dispose();
                motion.Completion.TrySetResult();
            }
        }, "Material non-touch scroll");
    }
}
