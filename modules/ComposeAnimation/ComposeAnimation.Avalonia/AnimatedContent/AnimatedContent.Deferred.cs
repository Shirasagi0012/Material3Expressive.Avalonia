// Fixed AnimatedContent.kt, PendingAnimatedContentTransitionScope. Apache-2.0.
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

public partial class AnimatedContent
{
    private sealed record Preview(object? InitialState, object? TargetState, ContentTransform Transform);
    private Preview? _preview;

    // Preview is from the committed target, even if a different page is still exiting.
    // Scope and effects live for the whole pending segment, across layout and child changes.
    private void UpdatePreview(Transition<object?> parent)
    {
        if (parent.IsSeeking || this is Crossfade)
        {
            _preview = null;
            return;
        }

        var initial = parent.TargetState;
        var target = parent.PendingTargetState;
        if (!parent.HasPendingTargetState || KeysEqual(initial, target))
        {
            if (_preview is not { } cancelled) return;
            // An idle cancellation changes Segment without firing TargetChanging.
            ApplyOutgoingTransforms(cancelled.TargetState, initial);
            return;
        }

        if (_preview is { } previous && Equals(initial, previous.InitialState) &&
            Equals(target, previous.TargetState)) return;

        if (_preview is { } replaced && !KeysEqual(replaced.TargetState, target) &&
            SlotFor(replaced.TargetState) is { } outgoing)
            outgoing.Exit = ResolveCurrentTransform(new AnimatedContentTransitionScope(this, outgoing.State, initial)).Exit;

        var scope = new AnimatedContentTransitionScope(this, initial, target);
        var transform = ResolveCurrentTransform(scope);
        _preview = new Preview(initial, target, transform);
        if (SlotFor(target) is { } slot)
        {
            slot.Enter = transform.Enter;
            slot.Exit = ExitTransition.None;
            slot.ApplyZIndex(transform.TargetContentZIndex);
        }
    }
}
