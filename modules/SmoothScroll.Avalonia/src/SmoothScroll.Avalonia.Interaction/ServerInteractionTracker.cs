using System.Diagnostics;
using Avalonia;
using Avalonia.Rendering.Composition.Transport;
using Avalonia.Threading;
using Avalonia.Utilities;

namespace SmoothScroll.Avalonia.Interaction;

internal partial class ServerInteractionTracker : IDisposable
{
    private int _count;
    private event Action<Vector, double>? ViewChanged;

    internal void Observe(Action<Vector, double> observe)
    {
        if (_disposed) return;
        ViewChanged += observe;
        observe(new(Position.X, Position.Y), Scale);
    }

    internal void Unobserve(Action<Vector, double> observe) => ViewChanged -= observe;

    private InteractionTrackerState? _state;
    private InteractionTracker? _client;
    private readonly Queue<Action<InteractionTracker>> _pendingClientActions = [];
    private InteractionTrackerContentBounds? _contentBounds;

    internal double OverscrollElasticity { get; private set; } = 0.5;

    internal double OverscrollBounceRate { get; private set; } = 1;


    partial void Initialize()
    {
        _scale = 1;
        _minScale = InteractionTracker.DefaultMinScale;
        _maxScale = InteractionTracker.DefaultMaxScale;
        _positionInertiaDecayRate = InteractionTracker.DefaultPositionDecayRate;
        _scaleInertiaDecayRate = InteractionTracker.DefaultInertiaDecayRate;
    }

    partial void OnFieldsDeserialized(InteractionTrackerChangedFields changed)
    {
        const InteractionTrackerChangedFields boundsFields =
            InteractionTrackerChangedFields.MinPosition
            | InteractionTrackerChangedFields.MinPositionAnimated
            | InteractionTrackerChangedFields.MaxPosition
            | InteractionTrackerChangedFields.MaxPositionAnimated;

        if ((changed & boundsFields) is not 0)
            State.ReceiveBoundsUpdate();

        if ((changed & (InteractionTrackerChangedFields.Position | InteractionTrackerChangedFields.Scale)) != 0)
            ViewChanged?.Invoke(new(Position.X, Position.Y), Scale);
    }

    public void AttachClient(InteractionTracker client)
    {
        if (_disposed)
            return;
        _client = client;
        Activate();
        _state ??= new IdleState(this, requestId: 0, isInitialIdleState: true);

        // Server jobs and composition batches use separate queues, so an immediate tracker
        // request can execute before this attachment job. Preserve those notifications in order.
        while (_pendingClientActions.TryDequeue(out var action))
            DispatchToClient(client, action);
    }

    internal void SetPosition(Vector3D newPosition, int requestId, bool notifyParticipant = true, bool forceNotify = false)
    {
        if (Position == newPosition && !forceNotify)
            return;
        var previousY = Position.Y;
        Position = newPosition;
        ViewChanged?.Invoke(new(newPosition.X, newPosition.Y), Scale);
        NotifyValuesChanged(newPosition, Scale, requestId);
        if (notifyParticipant && previousY != newPosition.Y)
            _movementParticipant?.OnPositionChanged(newPosition.Y);
    }

    internal double SetScale(double requested, Vector3D centerPoint, int requestId, bool forceNotify = false)
    {
        var newScale = InteractionTracker.ClampScale(requested, MinScale, MaxScale);
        if (MathUtilities.AreClose(Scale, newScale))
        {
            if (forceNotify)
                NotifyValuesChanged(Position, Scale, requestId);
            return Scale;
        }

        var scaleRatio = newScale / Scale;
        var currentPosition = Position;
        var deltaX = (centerPoint.X - (-currentPosition.X)) * (1 - scaleRatio);
        var deltaY = (centerPoint.Y - (-currentPosition.Y)) * (1 - scaleRatio);

        var scaledNewPosition = new Vector3D(
            currentPosition.X - deltaX,
            currentPosition.Y - deltaY,
            currentPosition.Z);

        if (State is InteractingState)
        {
            var raw = _manipulationPosition;
            _manipulationPosition = new Vector3D(
                raw.X - (centerPoint.X + raw.X) * (1 - scaleRatio),
                raw.Y - (centerPoint.Y + raw.Y) * (1 - scaleRatio), raw.Z);
        }
        Scale = newScale;
        GetPositionBounds();
        if (_contentBounds is not null || HasScrollParticipant)
            scaledNewPosition = ClampPosition(scaledNewPosition);
        SetPosition(scaledNewPosition, requestId, forceNotify: true);

        // Scale, bounds and position agree before inertia or rendering observes them.
        if (_contentBounds is not null)
            State.ReceiveBoundsUpdate();
        return Scale;
    }

    private void ConfigureContentBounds(InteractionTrackerContentBounds? bounds)
    {
        _contentBounds = bounds;
        if (bounds is null)
            return;

        SetPosition(ClampPosition(Position), requestId: 0);
        State.ReceiveBoundsUpdate();
    }

    internal void ChangeState(InteractionTrackerState newState)
    {
        _ = Interlocked.Increment(ref _count);
        WriteStateTransition(_count, _state?.Name ?? "<none>", newState.Name);
        _state = newState;
    }

    internal void NotifyIdleStateEntered(int requestId, bool isFromBinding, bool isInitialIdleState)
    {
        if (isInitialIdleState)
            return;

        PostToClient(client => client.RaiseIdleStateEntered(requestId, isFromBinding));
    }

    internal void NotifyInteractingStateEntered(int requestId, bool isFromBinding)
        => PostToClient(client => client.RaiseInteractingStateEntered(requestId, isFromBinding));

    internal void NotifyCustomAnimationStateEntered()
        => PostToClient(client => client.RaiseCustomAnimationStateEntered());

    internal void NotifyInertiaStateEntered(
        Vector3D modifiedRestingPosition,
        double modifiedRestingScale,
        Vector3D naturalRestingPosition,
        double naturalRestingScale,
        Vector3D positionVelocityInPixelsPerSecond,
        int requestId,
        float scaleVelocityInPercentPerSecond,
        bool isInertiaFromImpulse,
        bool isFromBinding)
    {
        PostToClient(client => client.RaiseInertiaStateEntered(
            modifiedRestingPosition,
            modifiedRestingScale,
            naturalRestingPosition,
            naturalRestingScale,
            positionVelocityInPixelsPerSecond,
            requestId,
            scaleVelocityInPercentPerSecond,
            isInertiaFromImpulse,
            isFromBinding));
    }

    internal void NotifyRequestIgnored(int requestId)
        => PostToClient(client => client.RaiseRequestIgnored(requestId));

    internal void ConfigurePhysics(double overscrollElasticity, double overscrollBounceRate)
    {
        var disableElasticity = OverscrollElasticity > 0 && overscrollElasticity == 0;
        OverscrollElasticity = overscrollElasticity;
        OverscrollBounceRate = overscrollBounceRate;
        if (disableElasticity && State is InteractingState or InertiaState)
        {
            SetPosition(ClampPosition(Position), 0);
            if (State is InteractingState) _manipulationPosition = Position;
        }
    }

    private InteractionTrackerState State => _state ??= new IdleState(this, requestId: 0, isInitialIdleState: true);

    private void NotifyValuesChanged(Vector3D position, double scale, int requestId)
        => PostToClient(client => client.RaiseValuesChanged(position, scale, requestId));

    private void PostToClient(Action<InteractionTracker> action)
    {
        if (_client is not { } client)
        {
            _pendingClientActions.Enqueue(action);
            return;
        }

        DispatchToClient(client, action);
    }

    private static void DispatchToClient(InteractionTracker client, Action<InteractionTracker> action) =>
        // A late batch must stay on this compositor's dispatcher, even after
        // the application has released the process-wide UI dispatcher.
        client.Compositor.Dispatcher.Post(() =>
        {
            // The presenter can detach while a batch of notifications is still queued.
            if (!client.IsDisposed)
                action(client);
        }, DispatcherPriority.Render);

    [Conditional("INTERACTION_TRACKER_TRACE")]
    private static void WriteStateTransition(int count, string previousState, string newState)
    {
        Debug.WriteLine($"{count}:{previousState} -> {newState}");
    }

    partial void DeserializeRequests(BatchStreamReader reader)
    {
        var requestCount = reader.Read<int>();
        for (var i = 0; i < requestCount; i++)
        {
            var request = reader.ReadObject();
            if (_disposed)
                continue;
            // Native snap retargeting still competes with a participant's live range.
            if (HasScrollParticipant && request is UpdateInertiaRestingPositionRequest ||
                request is (TryUpdateScaleRequest or AddScaleVelocityRequest or
                    StartAnimationRequest { ScaleCenterPoint: not null }) && !CanZoom)
            {
                NotifyRequestIgnored(((InteractionTrackerRequest)request).RequestId);
                continue;
            }
            if (request is TryUpdatePositionRequest or TryUpdateScaleRequest or BeginUserManipulationRequest or StartAnimationRequest)
            {
                CancelPendingRelease();
                _participantFrameClock?.Stop();
                _movementParticipant?.OnCancelled();
            }
            switch (request)
            {
                case ConfigureVerticalScrollRequest configureMovement:
                    ConfigureVerticalScroll(configureMovement.Factory, configureMovement.PreFling, configureMovement.PostFling);
                    break;
                case CancelScrollRequest:
                    CancelScroll();
                    break;
                case ConfigureScrollReleaseRequest configureRelease:
                    CancelPendingRelease();
                    _preFling = configureRelease.PreFling;
                    _postFling = configureRelease.PostFling;
                    break;
                case CompleteVerticalScrollRequest completeVertical:
                    if (BeginScrollRelease(completeVertical.RequestId, default, startInertia: false, explicitCompletion: true)) break;
                    State.CancelMovement();
                    NotifyScrollIdle(ScrollMovementSource.Direct);
                    break;
                case ResumeScrollReleaseRequest resumeRelease:
                    ResumeScrollRelease(resumeRelease.ReleaseId, resumeRelease.Consumed);
                    break;
                case CompleteScrollPostFlingRequest completePostFling:
                    CompleteScrollPostFling(completePostFling.ReleaseId);
                    break;
                case AbortScrollReleaseRequest abortRelease:
                    if (_pendingRelease?.Id == abortRelease.ReleaseId) CancelPendingRelease();
                    break;
                case ScrollParticipantUpdateRequest update:
                    if (_movementParticipant is { } participant)
                    {
                        var oldY = Math.Clamp(Position.Y, _minimumPosition.Y, _maximumPosition.Y);
                        var stretched = participant.SupportsOverscroll && oldY != Position.Y &&
                            State is InteractingState or InertiaState;
                        update.Update(participant);
                        var body = ClampPosition(Position);
                        // Appearance updates should not end a pull. Disable or a changed edge
                        // does invalidate it. Never mirror the elastic projection as body motion.
                        var visible = stretched && participant.SupportsOverscroll && body.Y == oldY
                            ? new Vector3D(body.X, Position.Y, body.Z) : body;
                        SetPosition(visible, update.RequestId, notifyParticipant: false);
                        participant.OnPositionChanged(body.Y);
                        EnsureParticipantFrames();
                    }
                    break;
                case VerticalScrollDeltaRequest directMovement:
                    PrepareForScrollInput(useInertia: false);
                    ApplyScrollDelta(new Vector3D(0, directMovement.Delta, 0), ScrollMovementSource.Direct,
                        InteractionTrackerValuesChangedArgs.UserRequestId);
                    break;
                case TryUpdatePositionRequest tryUpdatePositionRequest:
                    State.TryUpdatePosition(tryUpdatePositionRequest.Position, tryUpdatePositionRequest.ClampingOption, tryUpdatePositionRequest.RequestId);
                    break;
                case TryUpdateScaleRequest tryUpdateScaleRequest:
                    State.TryUpdateScale(
                        tryUpdateScaleRequest.Scale,
                        tryUpdateScaleRequest.CenterPoint,
                        tryUpdateScaleRequest.RequestId);
                    break;
                case BeginUserManipulationRequest beginUserManipulationRequest:
                    State.BeginUserManipulation(beginUserManipulationRequest.Position, beginUserManipulationRequest.Pointer);
                    break;
                case CompleteManipulationRequest completeManipulationRequest:
                    if (BeginScrollRelease(completeManipulationRequest.RequestId, default, startInertia: false)) break;
                    State.CompleteUserManipulation();
                    break;
                case ApplyManipulationDeltaRequest applyManipulationDeltaRequest:
                    CancelPendingRelease();
                    State.ApplyManipulationDelta(applyManipulationDeltaRequest.TranslationDelta);
                    break;
                case StartInertiaRequest startInertiaRequest:
                    _participantFrameClock?.Stop();
                    // Measure the pinch at release. A vertical pre-fling may resume on a later tick.
                    double? scaleVelocity = startInertiaRequest.IncludeScaleVelocity && CanZoom && State is InteractingState interacting
                        ? interacting.GetScaleReleaseVelocity() : null;
                    if (BeginScrollRelease(startInertiaRequest.RequestId, startInertiaRequest.LinearVelocity,
                            startInertia: true, scaleVelocity: scaleVelocity)) break;
                    State.StartInertia(startInertiaRequest.LinearVelocity, scaleVelocity);
                    break;
                case AddScaleVelocityRequest addScaleVelocityRequest:
                    // Reject invalid impulses before interrupting motion or pending release callbacks.
                    if (!(addScaleVelocityRequest.Delta > 0 && double.IsFinite(addScaleVelocityRequest.Delta))) break;
                    PrepareForScrollInput(addScaleVelocityRequest.UseInertia);
                    State.ApplyScaleDelta(
                        addScaleVelocityRequest.Origin,
                        addScaleVelocityRequest.Delta,
                        addScaleVelocityRequest.UseInertia);
                    break;
                case ApplyWheelDeltaRequest applyWheelDeltaRequest:
                    PrepareForScrollInput(applyWheelDeltaRequest.UseInertia);
                    State.ApplyWheelDelta(
                        applyWheelDeltaRequest.Delta,
                        applyWheelDeltaRequest.UseInertia);
                    break;
                case UpdateInertiaRestingPositionRequest updateInertiaRestingPositionRequest:
                    State.UpdateInertiaRestingPosition(
                        updateInertiaRestingPositionRequest.Position,
                        updateInertiaRestingPositionRequest.RequestId);
                    break;
                case StartAnimationRequest startAnimationRequest:
                    State.StartAnimation(
                        startAnimationRequest.Animation,
                        startAnimationRequest.RequestId,
                        startAnimationRequest.ScaleCenterPoint);
                    break;
                case ConfigurePhysicsRequest configurePhysicsRequest:
                    ConfigurePhysics(
                        configurePhysicsRequest.OverscrollElasticity,
                        configurePhysicsRequest.OverscrollBounceRate);
                    break;
                case ConfigureContentBoundsRequest configureContentBoundsRequest:
                    ConfigureContentBounds(configureContentBoundsRequest.Bounds);
                    break;
            }
        }
    }
}
