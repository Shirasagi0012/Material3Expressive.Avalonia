// DefaultPagerNestedScrollConnection and ScrollableNestedScrollConnection in
// Pager.kt / AbstractScrollableNode.kt at docs/upstream-baseline.json. Apache-2.0.
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SmoothScroll.Avalonia.Interaction;

namespace Material3Expressive.Foundation.Input;

// The page connection sits inside the scrollable connection. First return a
// partial page toward an adjacent snap, then offer the body unconsumed input.
internal interface IPagerNestedScroll : IMaterialNestedScrollConnection, IScrollGestureSource
{
    (float Fraction, float Size, float Stride) Grid { get; }
    bool IsScrollInProgress { get; }
    float DispatchPixels(float amount);
    Task SnapAsync(CancellationToken token);

    private int Sign => GestureAxis == Orientation.Horizontal &&
                        this is Control { FlowDirection: FlowDirection.RightToLeft } ? 1 : -1;

    float IMaterialNestedScrollConnection.OnPreScroll(Orientation axis, float available, bool isUserInput)
    {
        if (!isUserInput || available == 0 || axis != GestureAxis) return 0;
        var (fraction, size, stride) = Grid;
        if (MathF.Abs(fraction) <= 1e-6f) return 0;
        var offset = fraction * size;
        var next = offset - MathF.Sign(fraction) * stride;
        var offered = Math.Clamp(available, MathF.Min(offset, next), MathF.Max(offset, next));
        return Sign * DispatchPixels(Sign * offered);
    }

    float IMaterialNestedScrollConnection.OnPostScroll(Orientation axis, float consumed, float available, bool isUserInput)
    {
        if (available == 0 || axis != GestureAxis) return 0;
        // Stop an inner fling at the page boundary. Only user input can
        // transfer remaining distance to the pager's own scrollable.
        if (!isUserInput) throw new OperationCanceledException("Scroll cancelled");
        return IsScrollInProgress ? 0 : Sign * DispatchPixels(Sign * available);
    }

    async Task<float> IMaterialNestedScrollConnection.OnPostFlingAsync(Orientation axis, float consumed,
        float available, CancellationToken token)
    {
        if (axis != GestureAxis) return 0;
        // The page connection consumes all velocity on this axis. The outer
        // scrollable still settles a partial page with zero incoming velocity.
        if (!IsScrollInProgress) await SnapAsync(token);
        return available;
    }
}
