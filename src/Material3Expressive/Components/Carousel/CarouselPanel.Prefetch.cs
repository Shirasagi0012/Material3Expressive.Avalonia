using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

internal sealed partial class CarouselPanel
{
    private sealed class Prefetch(int index, bool forward)
    {
        internal readonly int Index = index;
        internal readonly bool Forward = forward;
        internal DispatcherOperation? Work;
        internal Control? Child;
        internal bool AddedToLogicalTree;
    }

    private Prefetch? _prefetch;
    private float? _lastPlacement;

    // PagerState.notifyPrefetch, calculatePrefetchIndex and cancelPrefetchIfVisibleItemsChanged.
    // Desktop Core schedules no work by default. On opt-in we use the UI dispatcher's
    // idle queue, elevating the request if one more delta would reach the next page.
    private void UpdatePrefetch(float scroll, float space)
    {
        var previous = _lastPlacement;
        _lastPlacement = scroll;
        if (!previous.HasValue || _beyondBounds is not null || _owner is not { } owner ||
            !this.IsAttachedToVisualTree()) return;

        var delta = scroll - previous.Value;
        var visible = VisibleIndices(scroll).ToArray();
        var (first, last) = PageRange(visible);
        int Next(bool forward) => forward ? last + 1 : first - 1;
        if (_prefetch is { } old && old.Index != Next(old.Forward)) CancelPrefetch();
        if (visible.Length == 0 || MathF.Abs(delta) <= .5f) return;

        // A snap can spring back against the release gesture. PagerState skips
        // speculative work on that pass. Programmatic and wheel flings use zero.
        var gesture = owner.FlingGestureDelta;
        if ((int)gesture != 0 && MathF.Sign(delta) != MathF.Sign(-gesture)) return;
        var forward = delta > 0;
        var index = Next(forward);
        if (_prefetch?.Index != index) CancelPrefetch();
        if ((uint)index >= (uint)Items.Count || _realized.ContainsKey(index)) return;
        var distance = forward ? (visible[^1] + 1) * PageStride - scroll - space : scroll - visible[0] * PageStride;
        var urgent = distance < MathF.Abs(delta);
        if (_prefetch is { } pending)
        {
            if (urgent && pending.Work is { } work) work.Priority = DispatcherPriority.Loaded;
            return;
        }

        var request = _prefetch = new Prefetch(index, forward);
        request.Work = Dispatcher.UIThread.InvokeAsync(() =>
        {
            request.Work = null;
            if (_prefetch != request || !this.IsAttachedToVisualTree()) return;
            var child = Prepare(index);
            if (_prefetch != request)
            {
                // Application code may change the collection in PreparingContainer.
                if (!_ownContainers.Remove(child)) owner.ItemContainerGenerator.ClearItemContainer(child);
                Recycle(child);
                return;
            }
            request.Child = child;
            request.AddedToLogicalTree = child.Parent is null;
            if (request.AddedToLogicalTree) owner.AttachForPrefetch(child);
            if (_prefetch == request) child.Measure(_pageConstraint);
        }, urgent ? DispatcherPriority.Loaded : DispatcherPriority.Background);
    }

    private Control? TakePrefetched(int index)
    {
        if (_prefetch is not { } request || request.Index != index) return null;
        _prefetch = null;
        request.Work?.Abort();
        // InsertInternalChild reuses an existing logical child. No second
        // preparation or template construction when the page becomes visible.
        return request.Child;
    }

    private void CancelPrefetch()
    {
        if (_prefetch is not { } request) return;
        _prefetch = null;
        request.Work?.Abort();
        if (request.Child is not { } child || _owner is not { } owner) return;
        if (!_ownContainers.Remove(child)) owner.ItemContainerGenerator.ClearItemContainer(child);
        if (request.AddedToLogicalTree) owner.DetachPrefetch(child);
        Recycle(child);
    }

    internal void ResetPrefetch()
    {
        _lastPlacement = null;
        CancelPrefetch();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ResetPrefetch();
        base.OnDetachedFromVisualTree(e);
    }
}
