using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

internal sealed partial class SharedVisualBackend(SharedTransitionHost host) : ISharedTransitionBackend
{
    private int _suppressGeneration;

    public bool Accepts(SharedTransitionPair pair)
    {
        var source = host.Endpoint(pair.Source);
        var target = host.Endpoint(pair.Target);
        if (source is null || target is null || source.Kind != target.Kind)
        {
            host.ReportDiagnostic(pair.Source.Key, source is null || target is null
                ? "Missing shared content endpoint." : "SharedElement and SharedBounds cannot pair.");
            return false;
        }
        if (source.Capture is null || target.Capture is null ||
            !ReferenceEquals(TopLevel.GetTopLevel(source), TopLevel.GetTopLevel(host)) ||
            !ReferenceEquals(TopLevel.GetTopLevel(target), TopLevel.GetTopLevel(host)))
        {
            host.ReportDiagnostic(pair.Source.Key, "Shared content is not in this host's top-level.");
            return false;
        }
        return true;
    }

    public bool IsLayoutPending(SharedTransitionParticipant participant)
        => host.Endpoint(participant) is SharedBounds { Remeasures: true } bounds && bounds.IsTargetLayoutPending;

    public ISharedTransitionPresentation Create(SharedTransitionMotion motion)
    {
        var source = host.Endpoint(motion.Pair.Source) ?? throw new InvalidOperationException("The source endpoint is gone.");
        var target = host.Endpoint(motion.Pair.Target) ?? throw new InvalidOperationException("The target endpoint is gone.");
        var overlay = host.Overlay ?? throw new InvalidOperationException("The host overlay is not in the template.");
        var generation = ++_suppressGeneration;
        var item = new SharedOverlayFlight(motion)
        {
            Source = source,
            Target = target,
            Rect = motion.Pair.SourceBounds,
            Fade = source.Kind == SharedContentKind.Element || motion.Pair.Preview is { Returning: true } ? 1 : 0,
            Clip = target.ClipToBounds || target.CornerRadius != default,
            ClipRadius = target.CornerRadius,
            Depth = target.TreeDepth,
            ZIndex = target.ZIndexInOverlay,
            RestingSize = target.Capture!.Bounds.Size,
            Parent = ParentItem(target)
        };
        try
        {
            item.TargetBrush = overlay.CreateBrush(target.Capture!);
            if (source.Kind == SharedContentKind.Bounds && motion.Pair.Preview is not { Returning: true })
            {
                item.SourceBrush = overlay.CreateBrush(source.Capture!);
                var spec = source is SharedBounds bounds ? bounds.FadeSpec : new SpringSpec<double>();
                item.FadeAnimation = motion.Session.Transition
                    .CreateDeferredAnimation(new ComposeAnimation.Runtime.DoubleConverter(), "SharedFade")
                    .Animate(_ => spec, 0d, null, _ => 1d);
            }
            source.Suppress!.SetSuppressed(true, generation);
            target.Suppress!.SetSuppressed(true, generation);
            overlay.Add(item);
            item.BoundsChanged = (_, args) =>
            {
                if (args.PropertyName != nameof(motion.Bounds.Value)) return;
                item.BoundsLive = true;
                Sample(item);
            };
            motion.Bounds.PropertyChanged += item.BoundsChanged;
            if (item.FadeAnimation is not null)
            {
                item.FadeChanged = (_, args) =>
                {
                    if (args.PropertyName != nameof(Transition<int>.TransitionAnimationState<double>.Value)) return;
                    Sample(item);
                };
                item.FadeAnimation.PropertyChanged += item.FadeChanged;
            }
            Sample(item);
            return new Presentation(this, item, generation);
        }
        catch
        {
            (source as SharedBounds)?.ClearFlight(motion);
            (target as SharedBounds)?.ClearFlight(motion);
            if (item.BoundsChanged is not null) motion.Bounds.PropertyChanged -= item.BoundsChanged;
            if (item.FadeChanged is not null && item.FadeAnimation is not null) item.FadeAnimation.PropertyChanged -= item.FadeChanged;
            source.Suppress?.SetSuppressed(false, generation);
            target.Suppress?.SetSuppressed(false, generation);
            overlay.Remove(item);
            throw;
        }
    }

    internal void Sample(SharedOverlayFlight item)
    {
        item.Rect = item.BoundsLive ? item.Motion.Bounds.Value : item.Motion.Pair.SourceBounds;
        if (item.Remeasures) item.Rect = new Rect(item.Rect.TopLeft,
            new Size(Math.Max(0, item.Rect.Width), Math.Max(0, item.Rect.Height)));
        if (_previews.TryGetValue(item.Motion.Pair.Target, out var preview) && preview.Item == item)
        {
            // Navigation can commit after a pulse but before the next placement.
            // Handoff starts at the last placed bounds, not the unplaced pulse.
            item.Rect = preview.Projected;
            host.InvalidateArrange();
        }
        item.Fade = item.FadeAnimation?.Value ?? item.Fade;
        item.Parent = ParentItem(item.Target);
        try
        {
            (item.Source as SharedBounds)?.SetFlight(item.Motion, item.Rect);
            (item.Target as SharedBounds)?.SetFlight(item.Motion, item.Rect);
            item.ReadyToDraw = (item.Source is not SharedBounds fromBounds || fromBounds.IsFlightLayoutReady(item.Motion)) &&
                (item.Target is not SharedBounds toBounds || toBounds.IsFlightLayoutReady(item.Motion));
        }
        catch (Exception error)
        {
            host.Scope?.ReportSessionError(error);
            item.Motion.Session.Cancel(SharedSessionEndReason.Failed);
            return;
        }
        static void Refresh(VisualBrush? brush, SharedTransitionContent content)
        {
            if (brush is null || content.Capture is not { } capture) return;
            var remeasure = content is SharedBounds { Remeasures: true };
            brush.Stretch = remeasure ? Stretch.None : Stretch.Fill;
            brush.TileMode = remeasure ? TileMode.None : TileMode.FlipXY;
            SharedTransitionOverlay.InvalidateBrush(brush, capture);
        }
        Refresh(item.SourceBrush, item.Source);
        Refresh(item.TargetBrush, item.Target);
        host.Overlay?.InvalidateVisual();
    }

    internal void Retarget(SharedOverlayFlight item, SharedTransitionPair pair, int generation)
    {
        var source = host.Endpoint(pair.Source);
        var target = host.Endpoint(pair.Target);
        if (source is null || target is null) return;
        item.PendingHandoff = null;
        var reversed = source == item.Target && target == item.Source;
        item.Source = source;
        item.Target = target;
        item.Clip = target.ClipToBounds || target.CornerRadius != default;
        item.ClipRadius = target.CornerRadius;
        item.Depth = target.TreeDepth;
        item.ZIndex = target.ZIndexInOverlay;
        item.Parent = ParentItem(target);
        item.RestingSize = target.Capture?.Bounds.Size ?? item.RestingSize;
        if (item.SourceBrush is not null && source.Capture is { } sourceCapture)
        {
            item.SourceBrush.Visual = sourceCapture;
            SharedTransitionOverlay.InvalidateBrush(item.SourceBrush, sourceCapture);
        }
        if (target.Capture is { } targetCapture)
        {
            item.TargetBrush.Visual = targetCapture;
            SharedTransitionOverlay.InvalidateBrush(item.TargetBrush, targetCapture);
        }
        if (reversed && item.FadeAnimation is not null)
        {
            var current = item.FadeAnimation.Value;
            var inverted = new AnimationVector(1) { [0] = -item.FadeAnimation.VelocityVector[0] };
            var spec = source is SharedBounds bounds ? bounds.FadeSpec : new SpringSpec<double>();
            item.FadeAnimation.UpdateForced(_ => 1, _ => spec, 1 - current, inverted);
            item.Fade = 1 - current;
        }
        source.Suppress?.SetSuppressed(true, generation);
        target.Suppress?.SetSuppressed(true, generation);
        Sample(item);
    }

    internal void End(SharedOverlayFlight item, SharedSessionEndReason reason, int generation)
    {
        if (item.BoundsChanged is not null) item.Motion.Bounds.PropertyChanged -= item.BoundsChanged;
        if (item.FadeChanged is not null && item.FadeAnimation is not null)
            item.FadeAnimation.PropertyChanged -= item.FadeChanged;
        host.Overlay?.Remove(item);
        var source = item.Source;
        var target = item.Target;
        (source as SharedBounds)?.ClearFlight(item.Motion);
        (target as SharedBounds)?.ClearFlight(item.Motion);
        if (reason is SharedSessionEndReason.Superseded or SharedSessionEndReason.ScopeDisposed
            or SharedSessionEndReason.Seeking or SharedSessionEndReason.ParticipantRemoved)
        {
            source.Suppress?.SetSuppressed(false, generation);
            target.Suppress?.SetSuppressed(false, generation);
            return;
        }
        var targetUsable = target.IsAttachedToVisualTree() &&
            target.Participant?.Visibility.TargetState == EnterExitState.Visible;
        if (reason == SharedSessionEndReason.Completed ||
            (targetUsable && reason is SharedSessionEndReason.Cancelled or SharedSessionEndReason.Failed))
        {
            target.Suppress?.SetSuppressed(false, generation);
            return;
        }
        source.Suppress?.SetSuppressed(false, generation);
        if (target.IsAttachedToVisualTree()) target.Suppress?.SetSuppressed(false, generation);
    }

    private SharedOverlayItem? ParentItem(SharedTransitionContent content)
    {
        var parent = content.ParentShared;
        return parent is null ? null : host.Overlay?.Items.FirstOrDefault(i => i.Target == parent || i.Source == parent);
    }

    internal void LayoutCompleted()
    {
        if (host.Overlay is not { } overlay) return;
        foreach (var entry in overlay.Items.ToArray())
        {
            if (entry is not SharedOverlayFlight item || !item.Remeasures || item.Motion.Session.IsClosed) continue;
            if (TopLevel.GetTopLevel(item.Source) != TopLevel.GetTopLevel(host) ||
                TopLevel.GetTopLevel(item.Target) != TopLevel.GetTopLevel(host))
            {
                item.Motion.Session.Cancel(SharedSessionEndReason.ParticipantRemoved);
                continue;
            }
            if (item.PendingHandoff is not null &&
                (item.Source is SharedBounds staleSource && !staleSource.IsFlightTargetCurrent(item.Motion) ||
                 item.Target is SharedBounds staleTarget && !staleTarget.IsFlightTargetCurrent(item.Motion)))
            {
                // A same-rectangle target rebuild still invalidates the handoff. Retargeting
                // re-arms Session completion and refreshes both endpoint generation tokens.
                item.Motion.InvalidateLayout();
                continue;
            }
            var sourceReady = item.Source is not SharedBounds source || source.IsFlightLayoutReady(item.Motion, item.PendingHandoff);
            var targetReady = item.Target is not SharedBounds target || target.IsFlightLayoutReady(item.Motion, item.PendingHandoff);
            item.ReadyToDraw = sourceReady && targetReady;
            if (!item.ReadyToDraw) continue;
            // Invalidate after real layout has committed, so the brush captures this sample's
            // reflowed content. Stretch.None presents the measured surface at its own size.
            if (item.SourceBrush is { } brush && item.Source.Capture is { } from)
                SharedTransitionOverlay.InvalidateBrush(brush, from);
            if (item.Target.Capture is { } to) SharedTransitionOverlay.InvalidateBrush(item.TargetBrush, to);
            overlay.InvalidateVisual();
            if (item.PendingHandoff is { } handoff) item.Motion.TryComplete(handoff);
        }
    }

    private void HandoffReady(SharedOverlayFlight item, SharedTransitionHandoff handoff)
    {
        if (!item.Remeasures) { item.Motion.TryComplete(handoff); return; }
        // Runtime completion precedes Avalonia layout. Keep endpoint retention and the overlay
        // until a completed layout verifies this generation/revision's final geometry.
        item.PendingHandoff = handoff;
        Sample(item);
        (item.Target as SharedBounds)?.PrepareHandoff(item.Motion);
        host.InvalidateArrange();
    }

    private sealed class Presentation(SharedVisualBackend backend, SharedOverlayFlight item, int generation) : ISharedTransitionPresentation
    {
        private Action? _stopWaiting;

        public void Retarget(SharedTransitionPair pair)
        {
            _stopWaiting?.Invoke();
            backend.Retarget(item, pair, generation);
        }

        public void HandoffReady(SharedTransitionHandoff handoff)
        {
            _stopWaiting?.Invoke();
            // The incoming page can still be returning from its manual parallax after
            // the shared rect has reached its destination. Releasing now would move
            // the capture by the remaining offset. Never wait for the completion link.
            if (item.Motion.Pair.Preview is not null &&
                PageLayer(item.Target)?.Motion is { IsReturningToRest: true } page)
            {
                Transition root = item.Motion.Session.Transition;
                while (root.ParentTransition is { } parent) root = parent;
                void OnFrame(object? sender, PropertyChangedEventArgs args)
                {
                    if (args.PropertyName != nameof(Transition.PlayTime) || page.IsReturningToRest) return;
                    _stopWaiting?.Invoke();
                    backend.HandoffReady(item, handoff);
                }
                root.PropertyChanged += OnFrame;
                _stopWaiting = () =>
                {
                    root.PropertyChanged -= OnFrame;
                    _stopWaiting = null;
                };
                return;
            }
            backend.HandoffReady(item, handoff);
        }

        public void End(SharedSessionEndReason reason)
        {
            _stopWaiting?.Invoke();
            backend.End(item, reason, generation);
        }
    }
}
