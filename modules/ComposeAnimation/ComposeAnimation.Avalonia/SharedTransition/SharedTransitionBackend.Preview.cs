// Fixed SharedElementEntry.kt (drawInOverlay), SharedContentNode.kt (updateDeferredHandoffValues).
// Apache-2.0.
using Avalonia;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

internal sealed partial class SharedVisualBackend
{
    // The pending intent has no shared timeline. A reversal can borrow an existing flight;
    // otherwise only the outgoing capture is drawn, even when the incoming page is visible.
    private sealed class Preview(SharedTransitionParticipant target, SharedOverlayItem item, int generation)
    {
        internal SharedTransitionParticipant Target { get; } = target;
        internal SharedOverlayItem Item { get; } = item;
        internal int Generation { get; } = generation;
        internal MutableTransformState? Transform;
        internal Point Pivot;
        internal Rect Layout;
        internal Rect Projected;
        internal bool Updated;
        internal bool Returning;

        internal void Project(Rect bounds)
        {
            Layout = bounds;
            var scale = Transform?.Current.Scale ?? 1;
            var offset = Transform?.Current.Offset ?? default;
            Projected = new Rect(Pivot + (bounds.TopLeft - Pivot) * scale + offset, bounds.Size * scale);
            Item.PreviewScale = scale;
            Item.Rect = Projected;
        }

        internal SharedPreviewHandoff Handoff()
        {
            if (Transform is null) return new(Projected, null, Returning);
            var scale = Transform.ScaleVelocity?[0] ?? 0;
            var x = Transform.OffsetVelocity?[0] ?? 0;
            var y = Transform.OffsetVelocity?[1] ?? 0;
            return new(Projected, AnimationVector.From([
                (Layout.Left - Pivot.X) * scale + x, (Layout.Top - Pivot.Y) * scale + y,
                (Layout.Right - Pivot.X) * scale + x, (Layout.Bottom - Pivot.Y) * scale + y]), Returning);
        }
    }

    private readonly Dictionary<SharedTransitionParticipant, Preview> _previews = [];

    public SharedPreviewHandoff? PreviewHandoff(SharedTransitionPair pair)
    {
        if (_previews.TryGetValue(pair.Source, out var preview) && preview.Target == pair.Target)
            return preview.Handoff();
        return _previews.TryGetValue(pair.Target, out var back) && back.Returning && back.Target == pair.Source
            ? back.Handoff() : null;
    }

    internal void PrepareReturn(SharedTransitionScope scope)
    {
        Dictionary<SharedTransitionParticipant, EnterExitState>? previous = null;
        foreach (var (source, preview) in _previews)
        {
            if (preview.Returning || source.Visibility.HasPendingTargetState ||
                source.Visibility.TargetState != EnterExitState.Visible ||
                preview.Target.Visibility.TargetState == EnterExitState.Visible) continue;
            preview.Returning = true;
            previous ??= [];
            previous[source] = EnterExitState.PostExit;
            previous[preview.Target] = EnterExitState.Visible;
        }
        if (previous is not null) scope.ReturnFromPreview(previous);
    }

    internal void ForgetPreview(SharedTransitionParticipant participant)
    {
        if (_previews.Count == 0) return;
        if (_previews.ContainsKey(participant)) EndPreview(participant);
        else if (_previews.FirstOrDefault(p => p.Value.Target == participant).Key is { } source)
            EndPreview(source);
    }

    private void EndPreview(SharedTransitionParticipant source)
    {
        var preview = _previews[source];
        _previews.Remove(source);
        var item = preview.Item;
        if (item is SharedOverlayFlight flight)
        {
            flight.PreviewScale = 1;
            if (!flight.Motion.Session.IsClosed && flight.Motion.Pair.Target == source)
                Sample(flight);
            return;
        }
        host.Overlay?.Remove(item);
        item.Source.Suppress?.SetSuppressed(false, preview.Generation);
        item.Target.Suppress?.SetSuppressed(false, preview.Generation);
    }

    internal void UpdatePreviews(IEnumerable<SharedTransitionParticipant> registrations)
    {
        if (host.Overlay is not { } overlay) return;
        var pending = registrations.Any(p => p.Visibility.HasPendingTargetState);
        if (!pending && _previews.Count == 0) return;

        foreach (var preview in _previews.Values) preview.Updated = false;
        if (pending)
        {
            foreach (var group in registrations.Where(p => p.IsActive && !p.IsDetached &&
                p.Visibility.HasPendingTargetState && !p.Visibility.IsSeeking).GroupBy(p => p.Key))
            {
                var outgoing = group.Where(p => p.Visibility.TargetState == EnterExitState.Visible).ToArray();
                var incoming = group.Where(p => p.Visibility.PendingTargetState == EnterExitState.Visible).ToArray();
                if (outgoing.Length != 1 || incoming.Length != 1 || outgoing[0] == incoming[0]) continue;
                UpdatePreview(outgoing[0], incoming[0], overlay);
            }
        }
        foreach (var source in _previews.Where(p => !p.Value.Updated).Select(p => p.Key).ToArray())
            EndPreview(source);
    }

    // AnimateEnterExit children share their owner's transition. The page owns the
    // outermost layer in that scope and supplies the pivot for the whole gesture.
    private static EnterExitLayout? PageLayer(SharedTransitionContent content) =>
        content.GetVisualAncestors().OfType<EnterExitLayout>()
            .LastOrDefault(l => l.Motion?.Scope.Transition == content.Participant?.Visibility);

    private void UpdatePreview(SharedTransitionParticipant source, SharedTransitionParticipant target, SharedTransitionOverlay overlay)
    {
        if (host.Endpoint(source) is not { Capture: { } capture } from ||
            host.Endpoint(target) is not { Capture: not null } to || from.Kind != to.Kind ||
            source.ReadLayoutBounds() is not { } bounds) return;
        var layer = PageLayer(from);
        if (layer is null || SharedLayoutBounds.ReadLayout(layer.Surface, host) is not { } parent) return;
        var transform = layer.Motion?.Manual is { IsMutating: true } manual ? manual : null;
        if (transform is null && PageLayer(to)?.Motion?.Manual is not { IsMutating: true }) return;

        var flight = overlay.Items.OfType<SharedOverlayFlight>()
            .FirstOrDefault(i => i.Motion.Pair.Target == source && i.Motion.Pair.Source == target);
        if (_previews.TryGetValue(source, out var preview) &&
            (preview.Target != target || preview.Item as SharedOverlayFlight != flight))
        {
            EndPreview(source);
            preview = null;
        }
        if (preview is null)
        {
            var generation = ++_suppressGeneration;
            SharedOverlayItem item = flight ?? new SharedOverlayItem
            {
                Source = from, Target = to, TargetBrush = overlay.CreateBrush(capture),
                Fade = 1, Depth = from.TreeDepth, RestingSize = capture.Bounds.Size
            };
            if (flight is null)
            {
                from.Suppress!.SetSuppressed(true, generation);
                to.Suppress!.SetSuppressed(true, generation);
                overlay.Add(item);
            }
            _previews.Add(source, preview = new(target, item, generation));
        }
        if (flight is null)
        {
            preview.Item.Clip = from.ClipToBounds || from.CornerRadius != default;
            preview.Item.ClipRadius = from.CornerRadius;
            preview.Item.ZIndex = from.ZIndexInOverlay;
            preview.Item.Parent = ParentItem(from);
            SharedTransitionOverlay.InvalidateBrush(preview.Item.TargetBrush, capture);
        }

        var origin = transform?.Current.Origin ?? new Point(.5, .5);
        preview.Pivot = new(parent.X + parent.Width * origin.X, parent.Y + parent.Height * origin.Y);
        preview.Transform = from.PermitTransformDuringDeferredTransition ? transform : null;
        preview.Project(flight?.Motion.Bounds.Value ?? bounds);
        preview.Updated = true;
        overlay.InvalidateVisual();
    }
}
