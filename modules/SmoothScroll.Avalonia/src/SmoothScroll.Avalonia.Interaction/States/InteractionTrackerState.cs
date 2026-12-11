using Avalonia;
using Avalonia.Input;
using Avalonia.Rendering.Composition.Animations;

namespace SmoothScroll.Avalonia.Interaction;

internal abstract class InteractionTrackerState
{
    private const double WheelImpulseDuration = 0.25;
    private const double ScaleImpulseDuration = 0.2;

    private protected ServerInteractionTracker _interactionTracker;

    internal abstract string Name { get; }

    protected InteractionTrackerState(ServerInteractionTracker interactionTracker)
    {
        _interactionTracker = interactionTracker;
    }

    protected static bool AllowsOverscroll(IPointer pointer) =>
        pointer.Type is PointerType.Touch or PointerType.Pen;

    protected static Vector3D GetWheelImpulseVelocity(Vector delta) =>
        new(delta.X / WheelImpulseDuration, delta.Y / WheelImpulseDuration, 0);

    protected static double GetScaleImpulseVelocity(double delta) =>
        Math.Log(delta) / ScaleImpulseDuration;

    protected abstract void EnterState();
    internal abstract void BeginUserManipulation(Point position, IPointer pointer);
    internal abstract void CompleteUserManipulation();
    internal abstract void ApplyManipulationDelta(Vector translationDelta);
    internal abstract void StartInertia(Vector linearVelocity, bool includeScaleVelocity);
    internal abstract void ReceiveBoundsUpdate();
    internal abstract void TryUpdatePositionWithAdditionalVelocity(Vector3D velocityInPixelsPerSecond, int requestId);
    internal abstract void TryUpdatePosition(Vector3D value, InteractionTrackerClampingOption option, int requestId);
    internal abstract void TryUpdateScale(double scale, Vector3D centerPoint, int requestId);

    internal void AddScaleVelocity(Point origin, double delta, bool useInertia)
    {
        // Ignore invalid input before a state can stop an animation or begin inertia.
        if (delta > 0 && double.IsFinite(delta))
            ApplyScaleDelta(origin, delta, useInertia);
    }

    protected virtual void ApplyScaleDelta(Point origin, double delta, bool useInertia)
    {
        if (useInertia)
        {
            _interactionTracker.ChangeState(new InertiaState(
                _interactionTracker,
                default,
                GetScaleImpulseVelocity(delta),
                origin,
                requestId: 0));
        }
        else
        {
            var scale = Math.Clamp(
                _interactionTracker.Scale * delta,
                _interactionTracker.MinScale,
                _interactionTracker.MaxScale);
            _interactionTracker.SetScale(
                scale,
                new Vector3D(origin.X, origin.Y, 0),
                InteractionTrackerValuesChangedArgs.UserRequestId);
        }
    }

    internal virtual void ApplyWheelDelta(Vector delta, bool useInertia)
    {
        if (useInertia)
        {
            // Wheel input can arrive before the pointer release reaches the composition thread.
            _interactionTracker.ChangeState(new InertiaState(
                _interactionTracker,
                GetWheelImpulseVelocity(delta),
                scaleVelocity: 0,
                scaleOrigin: default,
                requestId: 0));
            return;
        }

        _interactionTracker.ApplyScrollDelta(new Vector3D(delta.X, delta.Y, 0),
            ScrollMovementSource.Wheel, InteractionTrackerValuesChangedArgs.UserRequestId);
    }

    internal virtual void CancelMovement() =>
        _interactionTracker.ChangeState(new IdleState(_interactionTracker, requestId: 0));

    internal virtual void UpdateInertiaRestingPosition(Vector3D position, int requestId) =>
        _interactionTracker.NotifyRequestIgnored(requestId);

    internal virtual void StartAnimation(
        CompositionAnimation animation,
        int requestId,
        Vector3D? scaleCenterPoint = null)
    {
        _interactionTracker.NotifyRequestIgnored(requestId);
    }
}
