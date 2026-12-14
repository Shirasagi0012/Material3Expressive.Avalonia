// Fixed AnimatedContent.kt, PendingAnimatedContentTransitionScope. Apache-2.0.
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>Hand-driven effects applied to the current page and the proposed page, respectively.</summary>
public sealed class MutableContentTransform
{
    public MutableTransform? Initial { get; init; }
    public MutableTransform? Target { get; init; }

    /// <summary>Request a layout sample of both transforms after the shared gesture changes.</summary>
    public void Invalidate(ulong? timestampMilliseconds = null)
    {
        Initial?.Invalidate(timestampMilliseconds);
        if (!ReferenceEquals(Initial, Target)) Target?.Invalidate(timestampMilliseconds);
    }
}

public partial class AnimatedContent
{
    /// <summary>Evaluated once per pending segment with different keys on an external transition.</summary>
    public Func<IAnimatedContentTransitionScope, MutableContentTransform?>? MutableTransformSpec
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            if (_preview is null) return;
            _preview = null;
            Synchronize();
        }
    }

    private sealed record Preview(object? InitialState, object? TargetState, ContentTransform Transform,
        MutableContentTransform? Manual);
    private Preview? _preview;

    // AnimatedContent.kt keeps the active effects around a disposed layout.
    // A projection only needs the old current page until its successor settles.
    private (object? State, EnterExitEffects Exit)? _exitedCurrent;
    private const int MaxInterruptionRetention = 3;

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
        _preview = new Preview(initial, target, transform, MutableTransformSpec?.Invoke(scope));
        if (SlotFor(target) is { } slot)
        {
            slot.Enter = transform.Enter;
            slot.Exit = ExitTransition.None;
            slot.ApplyZIndex(transform.TargetContentZIndex);
        }
    }
}
