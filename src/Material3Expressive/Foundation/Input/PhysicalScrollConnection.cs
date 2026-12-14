using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;

namespace Material3Expressive.Foundation.Input;

// An embedded pager owns the drag. Forward only the unconsumed physical part
// to the enclosing viewport, never a second routed input or synthetic pointer.
internal sealed class PhysicalScrollConnection : IMaterialNestedScrollConnection
{
    private static readonly ConditionalWeakTable<ScrollViewer, PhysicalScrollConnection> Viewers = new();
    private readonly ScrollViewer _viewer;
    private CancellationTokenSource? _release;

    private PhysicalScrollConnection(ScrollViewer viewer) => _viewer = viewer;

    internal static PhysicalScrollConnection For(ScrollViewer viewer) =>
        Viewers.GetValue(viewer, static control => new(control));

    internal static bool Supports(ScrollViewer viewer) =>
        viewer.Presenter?.Child is not ILogicalScrollable { IsLogicalScrollEnabled: true };

    public float OnPreScroll(Orientation axis, float available, bool isUserInput)
    {
        if (isUserInput) _release?.Cancel();
        return 0;
    }

    public float OnPostScroll(Orientation axis, float consumed, float available, bool isUserInput)
    {
        if (available == 0 || !_viewer.IsAttachedToVisualTree()) return 0;
        var horizontal = axis == Orientation.Horizontal;
        var scale = (float)LayoutHelper.GetLayoutScale(_viewer);
        var direction = horizontal && _viewer.FlowDirection == FlowDirection.RightToLeft ? 1 : -1;
        var start = _viewer.Offset;
        var delta = available * direction / scale;
        var target = horizontal ? start.WithX(start.X + delta) : start.WithY(start.Y + delta);
        _viewer.SetCurrentValue(ScrollViewer.OffsetProperty, target);
        var distance = _viewer.Offset - start;
        return (float)(horizontal ? distance.X : distance.Y) * scale * direction;
    }

    public async Task<float> OnPostFlingAsync(Orientation axis, float consumed, float available, CancellationToken token)
    {
        if (MathF.Abs(available) <= 1 || !_viewer.IsAttachedToVisualTree() || !_viewer.IsScrollInertiaEnabled) return 0;
        _release?.Cancel();
        using var motion = AnimationScope.CreateAttachment(_viewer, "Nested viewport fling");
        using var release = CancellationTokenSource.CreateLinkedTokenSource(token, motion.Lifetime);
        _release = release;
        try
        {
            var remaining = await ScrollDecay.RunAsync(motion,
                (float)LayoutHelper.GetLayoutScale(_viewer), available, delta =>
                    MaterialScrollInput.DispatchScroll(_viewer, axis, delta,
                        amount => OnPostScroll(axis, 0, amount, false), isUserInput: false), release.Token);
            release.Token.ThrowIfCancellationRequested();
            return available - remaining;
        }
        finally
        {
            if (_release == release) _release = null;
        }
    }
}
