namespace SmoothScroll.Avalonia.Interaction;

/// <summary>The movement path, with offsets and velocities measured in DIP and DIP/second.</summary>
public enum ScrollMovementSource { Direct, Wheel, Inertia }

/// <summary>
/// Numeric compositor-thread input. Positive delta increases the scroll offset.
/// For Direct and Wheel, Velocity and ElapsedSeconds are zero because input sample timing is
/// not supplied by these input transactions. For Inertia, they contain the live velocity and integrated frame interval.
/// </summary>
public readonly record struct ScrollMovementContext(
    double Delta, double Velocity, double Position, double Minimum, double Maximum,
    double ElapsedSeconds, ScrollMovementSource Source)
{
    /// <summary>Current content height in DIP after compositor scaling, or null for explicit tracker bounds.</summary>
    public double? ScaledExtent { get; init; }
}

/// <summary>
/// One completed pre/body/post transaction, including transactions with a stationary body.
/// Direct and Wheel report zero Velocity and ElapsedSeconds as unavailable, following the input context.
/// </summary>
public readonly record struct ScrollMovementResult(
    double Requested, double PreConsumed, double SelfConsumed, double PostConsumed,
    double Remaining, double Position, double Velocity, double ElapsedSeconds,
    ScrollMovementSource Source);

/// <summary>Effective vertical body bounds in DIP, including compositor-owned viewport changes.</summary>
public readonly record struct ScrollBounds(double Minimum, double Maximum);

/// <summary>
/// Optional single-axis release trajectory sampled on the compositor thread.
/// By default time starts at the first new clock frame. Distance is cumulative signed DIP, velocity is DIP/s.
/// The clock and sampler must be thread-safe and independent of controls and dispatcher work.
/// A remainder larger than UnconsumedTolerance ends the trajectory at the current velocity.
/// </summary>
public sealed record VerticalScrollFling(TimeProvider Clock, TimeSpan Duration, double UnconsumedTolerance,
    Func<TimeSpan, (double Distance, double Velocity)> Sample)
{
    /// <summary>Use the timestamp at which the release starts, including a tick at that
    /// timestamp. Leave false if the release resumed inside an existing frame.</summary>
    public bool StartAtRelease { get; init; }

    /// <summary>Optional physical pixels per DIP for integer body movement. The body
    /// carries fractional pixels between samples. Nested consumers see the raw delta.</summary>
    public float? BodyPixelScale
    {
        get;
        init => field = value is { } scale && (!float.IsFinite(scale) || scale <= 0)
            ? throw new ArgumentOutOfRangeException(nameof(BodyPixelScale)) : value;
    }
}

/// <summary>Estimates vertical pointer velocity in DIP/s. Samples are chronological window
/// coordinates in DIP, from down through recognized moves, without the release event.
/// Timestamps are monotonic milliseconds. Positive velocity points down.</summary>
public delegate double VerticalTouchVelocityEstimator(
    ReadOnlySpan<(ulong Timestamp, double RootY)> samples, ulong releaseTime, double density);

public interface IScrollMovementParticipantFactory
{
    /// <summary>Creates the participant on the compositor thread, in tracker request order.</summary>
    IScrollMovementParticipant Create();

    /// <summary>Optional estimator for single-axis touch/pen drags using VerticalTouchSlop.
    /// Read on the UI thread during configuration. Null retains the native estimator.</summary>
    VerticalTouchVelocityEstimator? VerticalTouchVelocity => null;
}

/// <summary>
/// Vertical scroll participant. Every method runs on the compositor thread.
/// The participant must not read or mutate UI controls. Consumption must have the offered sign
/// and must not exceed the offered delta. Inertia resting-value overrides are excluded.
/// Zoom and touch overscroll each require an explicit opt-in.
/// </summary>
public interface IScrollMovementParticipant
{
    /// <summary>Accept scale changes, including pinch and inertia. Custom bounds must account for
    /// the current <see cref="ScrollMovementContext.ScaledExtent"/> without waiting for UI layout.</summary>
    bool SupportsZoom => false;
    /// <summary>Allow touch and pen to stretch the body after post-scroll. Only unconsumed
    /// distance stretches the visual. Reversing the pull unwinds it before the next offer.
    /// Logical body positions stay in range. Spring return is not another scroll transaction.</summary>
    bool SupportsOverscroll => false;
    double PreScroll(in ScrollMovementContext context);
    // Delta is what remains after pre-consumption and the clamped body's movement.
    double PostScroll(in ScrollMovementContext context, double selfConsumed);
    /// <summary>Called before movement and after each consumption stage. Must return finite ordered bounds.</summary>
    ScrollBounds GetVerticalBounds(in ScrollMovementContext context) =>
        new(context.Minimum, context.Maximum);
    /// <summary>Returns a trajectory after pre-fling, or null to retain the normal exponential decay.
    /// This applies only to a vertical manipulation release, never a wheel impulse or zoom.</summary>
    VerticalScrollFling? CreateVerticalFling(double velocity) => null;
    void OnScrollCompleted(in ScrollMovementResult result) { }
    /// <summary>
    /// Publishes the committed body position after absolute/animated movement or geometry correction.
    /// Configuration also invokes it even if unchanged. Completed pre/body/post transactions use
    /// OnScrollCompleted instead, so this callback never invents input consumption.
    /// </summary>
    void OnPositionChanged(double position) { }
    /// <summary>Actual input release or completed inertia, after optional asynchronous release callbacks;
    /// cancellation and configuration do not invoke this.</summary>
    void OnIdle(ScrollMovementSource source) { }
    /// <summary>
    /// Called at idle with zero, then with seconds since idle began while returning true.
    /// Use for compositor-owned settling. New input, cancellation and detachment stop the clock.
    /// </summary>
    bool OnFrame(double elapsedSeconds) => false;
    void OnCancelled() { }
    void Detach() { }
}
