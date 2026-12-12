using Avalonia;
using ComposeAnimation;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Motion;
using Material3Expressive.Foundation.Rendering;
using AnimatedCornerRadius = Material3Expressive.Foundation.Interaction.AnimatedCornerRadius;

namespace Material3Expressive.Components;

public sealed partial class MaterialSurface
{
    private AnimatedCornerRadius? _shapeMorph;
    private ShapeConfiguration _shapeConfiguration;
    private bool _shapeUsesCorners;
    private MaterialShape? _indicationPath;
    private bool _shapeConfigurationInitialized;
    private bool _shapeCommitPending;
    private bool _shapeInteractionDeferred;
    private int _shapeGeneration;
    private CancellationTokenSource? _shapeEffect;
    private Task? _shapeEffectTask;

    // Observation must not initialize an animation or expose its mutable controller.
    internal (bool IsRunning, double Progress, float Velocity, SpringSpec Spec)? CurrentShapeMotion =>
        _shapeMorph is { } morph ? (morph.IsRunning, morph.Progress, morph.Velocity, morph.Spec) : null;

    // The paths preserve identity. Their corner values must also be captured so
    // an in-place change to a mutable XAML shape invalidates the remembered state.
    private readonly record struct ShapeConfiguration(
        CornerRadius Rest, CornerRadius? Pressed, CornerRadius? Checked, SpringSpec Spec,
        MaterialShape? Path, MaterialShape? PressedPath, MaterialShape? CheckedPath,
        CornerShape? RestCorners, CornerShape? PressedCorners, CornerShape? CheckedCorners);

    private ShapeConfiguration CaptureShapeConfiguration(SpringSpec spec)
    {
        var rest = Shape;
        var pressed = PressedShape;
        var selected = CheckedShape;
        return new(CornerRadius, PressedCornerRadius, ButtonSurfaceState.GetCheckedCornerRadius(this), spec,
            rest, pressed, selected, CornerShape.FromMaterialShape(rest),
            CornerShape.FromMaterialShape(pressed), CornerShape.FromMaterialShape(selected));
    }

    private bool UsesShapeMorph => Shape is null
        ? PressedCornerRadius is not null || ButtonSurfaceState.GetCheckedCornerRadius(this) is not null
        : CanMorphCorners;

    private void ResetShapeMotion()
    {
        _shapeGeneration++;
        _shapeCommitPending = false;
        _shapeInteractionDeferred = false;
        _shapeEffect?.Cancel();
        _shapeEffect = null;
        _shapeEffectTask = null;
        _shapeMorph?.Dispose();
        _shapeMorph = null;
        _shapeConfigurationInitialized = false;
    }

    private void QueueShapeMorph()
    {
        if (_interactionController?.Motion is not { } motion || motion.Lifetime.IsCancellationRequested)
            return;

        // rememberAnimatedShape creates its initial state during composition. Subsequent
        // interaction/configuration changes are committed by recomposition before its effect.
        UpdateButtonBorder();
        // Required theme input can temporarily disappear during binding or reparenting.
        // Do not create a zero-stiffness spring or replace an effect's captured valid spec.
        if (!TryGetShapeMorphSpec(out var initialSpec))
            return;
        if (_shapeMorph is null && UsesShapeMorph)
            RecreateShapeMorph(motion, initialSpec);
        if (_shapeCommitPending)
            return;

        _shapeCommitPending = true;
        var generation = _shapeGeneration;
        _ = motion.Launch(async ct =>
        {
            if (!await motion.WaitForNextFrameAsync(ct)) return;
            if (generation != _shapeGeneration)
                return;
            _shapeCommitPending = false;
            if (_shapeInteractionDeferred)
                return;

            // Recheck after the composition frame: a resource may have been withdrawn while
            // this commit waited. The next valid property update queues the current target again.
            if (!TryGetShapeMorphSpec(out var spec))
                return;
            var target = SelectedShape;
            if (Shape is not null && !CanMorphCorners && !ReferenceEquals(_indicationPath, SelectedPath))
            {
                // Core Surface passes the selected Shape into ripple(focusRingShape). A
                // direct path switch replaces that indication node; active presses are not replayed.
                var replaced = _indicationPath is not null;
                _indicationPath = SelectedPath;
                if (replaced && ResetIndicationOnShapeChange) _interactionController?.ResetSourceIndication(preserveSurfaceMotion: true);
            }
            var current = CaptureShapeConfiguration(spec);
            var changed = _shapeConfiguration != current;
            var recreate = changed && (ButtonSurfaceState.GetResetOnShapeChange(this) || _shapeConfiguration.Spec != spec
                || _shapeUsesCorners != CanMorphCorners || (_shapeConfiguration.Path is null) != (current.Path is null));
            if (changed && !recreate) _shapeConfiguration = current;

            // SplitButton remembers by spec and keys its effect by the selected shape.
            // Changing an inactive shape must not cancel an animation to the same target.
            if (!recreate && (_shapeMorph is null || _shapeMorph.TargetShape == target))
                return;

            // LaunchedEffect cancels and joins the previous effect before running its replacement.
            // This also lets Animatable finish cancellation before the morph reads its velocity.
            _shapeEffect?.Cancel();
            if (_shapeEffectTask is { } previous)
            {
                try { await previous; }
                catch (OperationCanceledException) when (previous.IsCanceled) { }
            }
            if (ct.IsCancellationRequested) return;
            if (generation != _shapeGeneration)
                return;
            // Button/IconButton key(shapes), and AnimatedShape remembers by animationSpec.
            // A new configuration starts at its selected shape; a press keeps the existing state.
            if (recreate)
                RecreateShapeMorph(motion, spec);

            if (_shapeMorph is not { } shape)
                return;
            shape.Size = Bounds.Size;
            using var effect = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _shapeEffect = effect;
            var task = _shapeEffectTask = shape.AnimateToAsync(target, spec, effect.Token);
            try { await task; }
            finally
            {
                if (ReferenceEquals(_shapeEffect, effect))
                {
                    _shapeEffect = null;
                    _shapeEffectTask = null;
                }
            }
        }, "Shape composition");
    }

    private void RecreateShapeMorph(AnimationScope motion, SpringSpec spec)
    {
        // IconButton passes the shape instance to ripple(focusRingShape = shape). Replacing
        // AnimatedShape also replaces that indication node; ongoing interactions are not replayed.
        if (_shapeConfigurationInitialized && TemplatedParent is IconButton)
            _interactionController?.ResetSourceIndication(preserveSurfaceMotion: true);
        _shapeConfigurationInitialized = true;
        _shapeMorph?.Dispose();
        _shapeConfiguration = CaptureShapeConfiguration(spec);
        _shapeUsesCorners = CanMorphCorners;
        _indicationPath = SelectedPath;
        _shapeMorph = UsesShapeMorph
            ? new AnimatedCornerRadius(SelectedShape, spec, motion, UpdateInteractionVisuals) { Size = Bounds.Size }
            : null;
        UpdateInteractionVisuals();
    }

    private bool TryGetShapeMorphSpec(out SpringSpec spec)
    {
        var candidate = ButtonSurfaceState.GetShapeSpec(this) ?? ShapeAnimation;
        if (candidate is { } value && double.IsFinite(value.DampingRatio) && value.DampingRatio >= 0
            && double.IsFinite(value.Stiffness) && value.Stiffness > 0
            && float.IsFinite((float)value.VisibilityThreshold) && value.VisibilityThreshold >= 0)
        {
            // A zero threshold retains the runtime's documented unspecified-threshold semantics.
            spec = value;
            return true;
        }
        spec = default;
        return false;
    }
}
