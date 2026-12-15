using Avalonia;
using Avalonia.Rendering.Composition.Server;

namespace SmoothScroll.Avalonia.Interaction;

internal partial class ServerInteractionTracker
{
    private const double ReferenceRange = 2000;
    private IScrollMovementParticipant? _movementParticipant;
    private bool _disposed;
    private ParticipantFrameClock? _participantFrameClock;
    private Vector3D _minimumPosition, _maximumPosition;
    private Vector3D _manipulationPosition;
    private Func<double, CancellationToken, Task<double>>? _preFling;
    private Func<double, double, CancellationToken, Task<double>>? _postFling;
    private PendingRelease? _pendingRelease;
    private float _flingRemainderPx;

    private enum ReleasePhase { PreFling, Body, PostFling }
    private sealed record PendingRelease(int Id, Point Velocity, bool StartInertia, bool ExplicitCompletion,
        double? ScaleVelocity, ReleasePhase Phase = ReleasePhase.PreFling, double BodyVelocity = 0,
        ScrollMovementSource Source = ScrollMovementSource.Direct);

    internal bool HasScrollParticipant => _movementParticipant is not null;
    private bool CanZoom => _movementParticipant?.SupportsZoom != false;

    internal VerticalScrollFling? CreateVerticalFling(Vector velocity)
    {
        if (_movementParticipant is not { } participant || velocity.X != 0 || velocity.Y == 0)
            return null;
        // Custom scroll trajectories describe in-range body motion, not boundary return.
        if (participant.SupportsOverscroll && Position.Y != ClampPosition(Position).Y)
            return null;
        _flingRemainderPx = 0;
        return participant.CreateVerticalFling(velocity.Y);
    }

    public void Dispose()
    {
        if (_disposed) return;
        CancelScroll();
        _movementParticipant?.Detach();
        _movementParticipant = null;
        ViewChanged = null;
        _pendingClientActions.Clear();
        _client = null;
        if (IsActive) Deactivate();
        _disposed = true;
    }

    private void ConfigureVerticalScroll(IScrollMovementParticipantFactory? factory,
        Func<double, CancellationToken, Task<double>>? preFling,
        Func<double, double, CancellationToken, Task<double>>? postFling)
    {
        CancelScroll();
        _movementParticipant?.Detach();
        _movementParticipant = factory?.Create();
        _preFling = preFling;
        _postFling = postFling;
        SetPosition(ClampPosition(Position), 0, notifyParticipant: false);
        _movementParticipant?.OnPositionChanged(Position.Y);
    }

    private void CancelScroll()
    {
        _participantFrameClock?.Stop();
        _participantFrameClock = null;
        if (!CancelPendingRelease() && State is not IdleState)
            State.CancelMovement();
        _movementParticipant?.OnCancelled();
    }

    private void PrepareForScrollInput(bool useInertia)
    {
        CancelPendingRelease();
        var wasSettling = _participantFrameClock?.IsRunning == true;
        _participantFrameClock?.Stop();
        // Preserve ordinary wheel impulse accumulation and the participant's interruption policy.
        var interrupt = !useInertia && HasScrollParticipant && State is InertiaState or CustomAnimationState;
        if (interrupt) State.CancelMovement();
        if (interrupt || wasSettling) _movementParticipant?.OnCancelled();
    }

    internal void DispatchToUI(Action callback) => PostToClient(_ => callback());

    internal void NotifyScrollIdle(ScrollMovementSource source, double remainingVelocity = 0)
    {
        _participantFrameClock?.Stop();
        if (_pendingRelease is { Phase: ReleasePhase.Body } release && _postFling is { } callback)
        {
            _pendingRelease = release with { Phase = ReleasePhase.PostFling, Source = source };
            PostToClient(client => client.BeginScrollPostFling(release.Id,
                release.BodyVelocity - remainingVelocity, remainingVelocity, callback));
            return;
        }
        if (_movementParticipant is not { } participant) return;
        participant.OnIdle(source);
        _participantFrameClock = new ParticipantFrameClock(this, participant);
        _participantFrameClock.Start();
    }

    private void EnsureParticipantFrames()
    {
        if (_pendingRelease is not null || State is not IdleState || _participantFrameClock?.IsRunning == true || _movementParticipant is not { } participant)
            return;
        _participantFrameClock = new ParticipantFrameClock(this, participant);
        _participantFrameClock.Start();
    }

    // Keep the current manipulation state without starting a clock or notifying idle.
    // Its normal completion is resumed only after the UI callback, in request order.
    private bool BeginScrollRelease(int id, Point velocity, bool startInertia, bool explicitCompletion = false,
        double? scaleVelocity = null)
    {
        if (_preFling is null && _postFling is null) return false;
        CancelPendingRelease();
        _participantFrameClock?.Stop();
        if (State is InertiaState or CustomAnimationState) State.CancelMovement();
        _pendingRelease = new(id, velocity, startInertia, explicitCompletion, scaleVelocity);
        if (_preFling is { } callback)
            PostToClient(client => client.BeginScrollRelease(id, velocity.Y, callback));
        else ResumeScrollRelease(id, 0);
        return true;
    }

    private bool CancelPendingRelease()
    {
        if (_pendingRelease is not { } release) return false;
        _pendingRelease = null;
        PostToClient(client => client.CancelScrollRelease(release.Id));
        if (State is not IdleState)
            State.CancelMovement();
        return true;
    }

    private void ResumeScrollRelease(int id, double consumed)
    {
        if (_pendingRelease is not { Phase: ReleasePhase.PreFling } release || release.Id != id) return;
        _pendingRelease = _postFling is null ? null
            : release with { Phase = ReleasePhase.Body, BodyVelocity = release.Velocity.Y - consumed };
        if (release.StartInertia)
            State.StartInertia(new Vector(release.Velocity.X, release.Velocity.Y - consumed), release.ScaleVelocity);
        else if (release.ExplicitCompletion)
        {
            State.CancelMovement();
            NotifyScrollIdle(ScrollMovementSource.Direct);
        }
        else if (State is IdleState) NotifyScrollIdle(ScrollMovementSource.Direct);
        else State.CompleteUserManipulation();
    }

    private void CompleteScrollPostFling(int id)
    {
        if (_pendingRelease is not { Phase: ReleasePhase.PostFling } release || release.Id != id) return;
        _pendingRelease = null;
        NotifyScrollIdle(release.Source);
    }

    private ScrollMovementContext MovementContext(double delta = 0, double velocity = 0, double elapsedSeconds = 0,
        ScrollMovementSource source = ScrollMovementSource.Direct) =>
        new(delta, velocity, Position.Y, MinPosition.Y, MaxPosition.Y, elapsedSeconds, source)
        {
            ScaledExtent = _contentBounds?.Extent.Height * Scale,
        };

    // Only this method derives the effective range. UI geometry and participant geometry are inputs;
    // movement, absolute positioning, animation targets and geometry correction share its result.
    internal (Vector3D Minimum, Vector3D Maximum) GetPositionBounds(ScrollMovementContext? input = null)
    {
        if (_contentBounds is { } geometry)
            (MinPosition, MaxPosition) = geometry.Calculate(Scale);
        var minimum = MinPosition;
        var maximum = MaxPosition;
        if (_movementParticipant is { } participant)
        {
            var context = input ?? MovementContext();
            context = context with { Minimum = minimum.Y, Maximum = maximum.Y };
            // The last committed range distinguishes an elastic projection from body motion.
            if (participant.SupportsOverscroll)
                context = context with { Position = Math.Clamp(context.Position, _minimumPosition.Y, _maximumPosition.Y) };
            var bounds = participant.GetVerticalBounds(in context);
            if (!double.IsFinite(bounds.Minimum) || !double.IsFinite(bounds.Maximum) || bounds.Minimum > bounds.Maximum)
                throw new InvalidOperationException("Scroll participant bounds must be finite and ordered.");
            minimum = new(minimum.X, bounds.Minimum, minimum.Z);
            maximum = new(maximum.X, bounds.Maximum, maximum.Z);
        }
        _minimumPosition = minimum;
        _maximumPosition = maximum;
        return (minimum, maximum);
    }

    internal Vector3D ClampPosition(Vector3D position)
    {
        GetPositionBounds();
        return Vector3D.Clamp(position, _minimumPosition, _maximumPosition);
    }

    internal void SyncManipulationPosition()
    {
        GetPositionBounds();
        _manipulationPosition = OverscrollElasticity > 0
            ? new Vector3D(
                GetOriginalCoordinate(Position.X, _minimumPosition.X, _maximumPosition.X, OverscrollElasticity),
                GetOriginalCoordinate(Position.Y, _minimumPosition.Y, _maximumPosition.Y, OverscrollElasticity),
                GetOriginalCoordinate(Position.Z, _minimumPosition.Z, _maximumPosition.Z, OverscrollElasticity))
            : Vector3D.Clamp(Position, _minimumPosition, _maximumPosition);
    }

    /// <summary>
    /// The common compositor movement transaction. Input deltas use zero velocity/time; inertia
    /// supplies its integrated displacement and velocities before/after decay. Returns the next
    /// velocity after body boundaries or elastic bounce. Only the optional vertical stages consume
    /// externally; ordinary movement uses exactly the same body and position commit.
    /// </summary>
    internal Vector3D ApplyScrollDelta(Vector3D delta, ScrollMovementSource source, int requestId,
        bool allowOverscroll = false, double elapsedSeconds = 0,
        Vector3D velocity = default, Vector3D decayedVelocity = default, bool isManipulation = false,
        VerticalScrollFling? fling = null)
    {
        var participant = _movementParticipant;
        var context = MovementContext(delta.Y, velocity.Y, elapsedSeconds, source);
        GetPositionBounds(context);
        var interacting = State is InteractingState;
        var raw = interacting && participant is null ? _manipulationPosition : Position;
        // Preserve the original pointer sampler's Float conversion without rounding wheel input.
        if (isManipulation && participant is null)
        {
            delta = new((float)delta.X, (float)delta.Y, delta.Z);
            requestId = 0;
        }
        var elastic = allowOverscroll && OverscrollElasticity > 0;
        var x = MoveAxis(raw.X, delta.X, velocity.X, decayedVelocity.X,
            _minimumPosition.X, _maximumPosition.X, elastic && (participant is null || source == ScrollMovementSource.Inertia));
        var z = Math.Clamp(raw.Z + delta.Z, _minimumPosition.Z, _maximumPosition.Z);
        if (participant is null)
        {
            var y = MoveAxis(raw.Y, delta.Y, velocity.Y, decayedVelocity.Y,
                _minimumPosition.Y, _maximumPosition.Y, elastic);
            return Commit(y.Position, y.Velocity);
        }

        var initial = Math.Clamp(Position.Y, _minimumPosition.Y, _maximumPosition.Y);
        var stretch = 0d;
        var canStretch = elastic && participant.SupportsOverscroll;
        if (canStretch && initial != Position.Y)
        {
            if (source == ScrollMovementSource.Inertia)
            {
                var spring = ReturnToBoundary(Position.Y, initial, velocity.Y, elapsedSeconds);
                if ((spring.Position - initial) * (Position.Y - initial) >= 0)
                    return Commit(spring.Position, spring.Velocity);

                // Only an inward release fast enough to cross the edge reaches the participant.
                context = context with { Delta = spring.Position - initial };
                decayedVelocity = new Vector3D(decayedVelocity.X, spring.Velocity, decayedVelocity.Z);
            }
            else if (isManipulation)
            {
                // Reverse the uncompressed pointer distance first. The bar must not collapse
                // again while the content is still being pulled back to its boundary.
                stretch = _manipulationPosition.Y - initial;
                var unwind = Math.Clamp(-stretch, Math.Min(0, context.Delta), Math.Max(0, context.Delta));
                stretch += unwind;
                context = context with { Delta = context.Delta - unwind };
                if (context.Delta == 0) return Commit(initial, 0, stretch);
            }
        }

        var result = MoveParticipant(participant, context with { Position = initial }, fling?.BodyPixelScale);
        if (canStretch && isManipulation)
        {
            stretch += result.Remaining;
            if (stretch < 0 && result.Position != _minimumPosition.Y ||
                stretch > 0 && result.Position != _maximumPosition.Y)
                stretch = 0;
        }
        // The participant can keep moving even at a stationary body boundary.
        var stopped = fling?.UnconsumedTolerance is { } tolerance
            ? Math.Abs(result.Remaining) > tolerance
            : result.PreConsumed + result.SelfConsumed + result.PostConsumed == 0;
        var next = Commit(result.Position, stopped ? 0 : decayedVelocity.Y, stretch);
        participant.OnScrollCompleted(in result);
        return next;

        Vector3D Commit(double bodyY, double speed, double pull = 0)
        {
            var visible = pull == 0 ? bodyY
                : GetElasticCoordinate(bodyY + pull, _minimumPosition.Y, _maximumPosition.Y, OverscrollElasticity);
            var position = new Vector3D(x.Position, visible, z);
            if (interacting)
                _manipulationPosition = participant is null && isManipulation
                    ? raw + delta : new Vector3D(x.Position, bodyY + pull, z);
            SetPosition(position, requestId, notifyParticipant: false);
            return new(x.Velocity, speed, 0);
        }

        (double Position, double Velocity) MoveAxis(double start, double movement, double initialVelocity,
            double nextVelocity, double minimum, double maximum, bool allowsElasticity)
        {
            if (!allowsElasticity)
            {
                var next = Math.Clamp(start + movement, minimum, maximum);
                return (next, next <= minimum || next >= maximum ? 0 : nextVelocity);
            }
            if (source == ScrollMovementSource.Direct)
                return (GetElasticCoordinate(start + movement, minimum, maximum, OverscrollElasticity), 0);
            if (start < minimum || start > maximum)
                return ReturnToBoundary(start, Math.Clamp(start, minimum, maximum), initialVelocity, elapsedSeconds);
            return (start + movement, nextVelocity);
        }
    }

    private ScrollMovementResult MoveParticipant(IScrollMovementParticipant participant, ScrollMovementContext context,
        float? bodyPixelScale)
    {
        var requested = context.Delta;
        var pre = ValidateConsumption(participant.PreScroll(in context), requested);
        GetPositionBounds(context);

        var start = Math.Clamp(context.Position, _minimumPosition.Y, _maximumPosition.Y);
        var available = requested - pre;
        var end = Math.Clamp(start + available, _minimumPosition.Y, _maximumPosition.Y);
        var self = end - start;
        if (bodyPixelScale is { } scale)
        {
            // Pre-scroll can consume a fractional part of a sample. Accumulate
            // only what reaches the body, and round only the visible displacement.
            var origin = (float)(start * scale);
            var desired = origin + (float)(available * scale) + _flingRemainderPx;
            var limited = Math.Clamp(desired, (float)(_minimumPosition.Y * scale), (float)(_maximumPosition.Y * scale));
            var consumed = limited - origin;
            var pixels = MathF.Floor(consumed + .5f);
            _flingRemainderPx = consumed - pixels;
            end = Math.Clamp(start + pixels / (double)scale, _minimumPosition.Y, _maximumPosition.Y);
            if (desired == limited) self = available;
        }
        available -= self;
        context = context with { Delta = available, Position = end };
        var post = ValidateConsumption(participant.PostScroll(in context, self), available);
        GetPositionBounds(context);

        // A viewport change corrects geometry; it does not consume offered input.
        var final = Math.Clamp(end, _minimumPosition.Y, _maximumPosition.Y);
        return new(requested, pre, self, post, available - post, final, context.Velocity,
            context.ElapsedSeconds, context.Source);
    }

    private (double Position, double Velocity) ReturnToBoundary(
        double position, double target, double velocity, double elapsedSeconds)
    {
        if (elapsedSeconds <= 0) return (position, velocity);

        var offset = position - target;
        var frequency = 14 * OverscrollBounceRate;
        var phase = frequency * elapsedSeconds;
        // Keep the existing sampled trajectory while the damping term preserves the velocity sign.
        // Beyond that step size the discrete spring can oscillate or diverge. Integrate the same
        // critically damped equation exactly, including the velocity carried into the boundary.
        if (phase > .5)
        {
            var decay = Math.Exp(-phase);
            if (decay == 0) return (target, 0);
            var displacement = (offset * (1 + phase) + velocity * elapsedSeconds) * decay;
            var next = target + displacement;
            // If rounding landed on the boundary before a crossing, don't send the residual
            // spring velocity into free motion on the next frame.
            if (next == target && displacement * offset > 0) return (target, 0);
            return (next, (velocity * (1 - phase) - offset * frequency * phase) * decay);
        }

        var acceleration = -2 * frequency * velocity - frequency * frequency * offset;
        var nextVelocity = velocity + acceleration * elapsedSeconds;
        return (position + nextVelocity * elapsedSeconds, nextVelocity);
    }

    private sealed class ParticipantFrameClock(ServerInteractionTracker tracker,
        IScrollMovementParticipant participant) : ServerObject(tracker.Compositor), IServerClockItem
    {
        private TimeSpan _started;
        private bool _running;
        internal bool IsRunning => _running;
        internal void Start()
        {
            _started = Compositor.Clock.Elapsed;
            var continueFrames = participant.OnFrame(0);
            tracker.SetPosition(tracker.ClampPosition(tracker.Position), 0);
            if (!continueFrames)
                return;
            _running = true;
            Compositor.Animations.AddToClock(this);
        }
        internal void Stop()
        {
            if (!_running)
                return;
            _running = false;
            Compositor.Animations.RemoveFromClock(this);
        }
        public void OnTick()
        {
            if (!_running)
                return;
            if (!participant.OnFrame((Compositor.Clock.Elapsed - _started).TotalSeconds))
                Stop();
            tracker.SetPosition(tracker.ClampPosition(tracker.Position), 0);
        }
    }

    private static double ValidateConsumption(double consumed, double available)
    {
        // A consumer commonly returns clamp(position + delta) - position. Subtraction can
        // exceed the offered delta by an ulp, although it consumed exactly that movement.
        // Normalize at subpixel numeric tolerance; reject actual contract violations.
        const double consumptionTolerance = 1e-7; // DIP, far below visible geometry precision.
        var minimum = Math.Min(0, available);
        var maximum = Math.Max(0, available);
        if (!double.IsFinite(consumed) || consumed < minimum - consumptionTolerance || consumed > maximum + consumptionTolerance)
            throw new InvalidOperationException("Scroll participant consumption must be finite, have the offered sign and not exceed the offered delta.");
        return Math.Clamp(consumed, minimum, maximum);
    }

    private static double GetElasticCoordinate(double current, double min, double max, double tension)
    {
        (min, max) = GetOrderedBounds(min, max);

        if (double.IsNaN(current))
        {
            return min;
        }

        if (current < min)
        {
            return min - CalculateOffset(min - current, tension);
        }

        if (current > max)
        {
            return max + CalculateOffset(current - max, tension);
        }

        return current;
    }

    private static double GetOriginalCoordinate(double elasticPoint, double min, double max, double tension)
    {
        (min, max) = GetOrderedBounds(min, max);

        if (elasticPoint < min)
        {
            var offset = CalculateInverseOffset(min - elasticPoint, tension);
            return SubtractWithSaturation(min, offset);
        }

        if (elasticPoint > max)
        {
            var offset = CalculateInverseOffset(elasticPoint - max, tension);
            return AddWithSaturation(max, offset);
        }

        return double.IsNaN(elasticPoint) ? min : elasticPoint;
    }

    private static (double Min, double Max) GetOrderedBounds(double min, double max)
    {
        var minIsNaN = double.IsNaN(min);
        var maxIsNaN = double.IsNaN(max);

        if (minIsNaN && maxIsNaN)
        {
            return (0, 0);
        }

        if (minIsNaN)
        {
            min = max;
        }

        if (maxIsNaN)
        {
            max = min;
        }

        return min <= max ? (min, max) : (max, min);
    }

    private static double CalculateOffset(double distance, double tension)
    {
        if (distance <= 0 || tension <= 0 || double.IsNaN(distance) || double.IsNaN(tension))
        {
            return 0;
        }

        if (double.IsPositiveInfinity(distance))
        {
            return ReferenceRange * tension;
        }

        return (distance / (distance + ReferenceRange)) * ReferenceRange * tension;
    }

    private static double CalculateInverseOffset(double resultOffset, double tension)
    {
        if (resultOffset <= 0 || tension <= 0 || double.IsNaN(resultOffset) || double.IsNaN(tension))
        {
            return 0;
        }

        double limit = ReferenceRange * tension;

        if (limit <= 0 || double.IsNaN(limit) || double.IsPositiveInfinity(resultOffset) || resultOffset >= limit)
        {
            return double.MaxValue;
        }

        var denominator = limit / resultOffset - 1.0;
        if (denominator <= 0 || double.IsNaN(denominator))
        {
            return double.MaxValue;
        }

        var offset = ReferenceRange / denominator;
        return double.IsNaN(offset) || double.IsInfinity(offset) ? double.MaxValue : offset;
    }

    private static double AddWithSaturation(double value, double offset)
    {
        var result = value + offset;
        return double.IsNaN(result) || double.IsPositiveInfinity(result) ? double.MaxValue : result;
    }

    private static double SubtractWithSaturation(double value, double offset)
    {
        var result = value - offset;
        return double.IsNaN(result) || double.IsNegativeInfinity(result) ? double.MinValue : result;
    }
}
