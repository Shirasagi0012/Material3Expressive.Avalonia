namespace ComposeAnimation.Runtime;

/// <summary>
/// Anchors a transition to its first wall-clock sample and its saved play position.
/// Backdating a TimeSpan by position * scale can erase sub-tick offsets or overflow.
/// A change of scale still recomputes from the same origin (Transition.kt).
/// </summary>
internal readonly record struct PlaybackOrigin(TimeSpan Frame, TimeSpan Position, double Scale)
{
    internal TimeSpan At(TimeSpan frame, double scale)
    {
        var delta = (Int128)frame.Ticks - Frame.Ticks;
        if (scale == Scale)
        {
            if (delta == 0) return Position;
            if (scale == 1) return TimeSpan.FromTicks(long.CreateSaturating(Position.Ticks + delta));
        }

        var carried = Position == TimeSpan.Zero ? 0 : Position.Ticks * (Scale / scale);
        return TimeSpan.FromTicks(long.CreateSaturating(Math.Round(carried + (double)delta / scale)));
    }
}

/// <summary>
/// Animatable, SuspendAnimation and seekable playback accumulate frame deltas.
/// Each frame adds the frame delta divided by the effective duration
/// scale read at that frame, so a scale change applies from the next frame without a jump or a
/// restart. The fractional tick left by the division is carried to the next frame, so long runs
/// at a non-integer ratio do not drift. The first frame after a start or <see cref="Pause"/> adds
/// nothing: inactive time is not counted and a resumed run continues from <see cref="PlayTime"/>.
/// </summary>
internal struct PlayTimeAccumulator
{
    private TimeSpan _last;
    private bool _hasLast;
    private double _remainder;

    public TimeSpan PlayTime { get; private set; }

    /// <summary>True when <paramref name="frame"/> is earlier than the previous frame.</summary>
    public readonly bool IsBeforeLast(TimeSpan frame) => _hasLast && frame < _last;

    /// <summary>Adds this frame's delta at <paramref name="scale"/> (0 adds nothing) and returns the play time.</summary>
    public TimeSpan Advance(TimeSpan frame, double scale)
    {
        PlayTime = Add(PlayTime, AdvanceDelta(frame, scale));
        return PlayTime;
    }

    internal static TimeSpan Add(TimeSpan position, TimeSpan delta) =>
        TimeSpan.FromTicks(long.CreateSaturating((Int128)position.Ticks + delta.Ticks));

    // Seeking hands the clock to another segment. Give it the next delta directly
    // so an earlier segment hitting TimeSpan.MaxValue cannot stall its successor.
    internal TimeSpan AdvanceDelta(TimeSpan frame, double scale)
    {
        var ticks = Int128.Max(0, (Int128)frame.Ticks - _last.Ticks);
        var advance = _hasLast && scale > 0;
        _last = frame;
        _hasLast = true;
        if (!advance) return TimeSpan.Zero;
        if (scale == 1 && _remainder == 0) return TimeSpan.FromTicks(long.CreateSaturating(ticks));

        var exact = (double)ticks / scale + _remainder;
        var whole = Math.Round(exact);
        _remainder = double.IsFinite(exact) ? exact - whole : 0;
        return TimeSpan.FromTicks(long.CreateSaturating(whole));
    }

    /// <summary>Keeps the play time; the next frame starts a new delta chain.</summary>
    public void Pause()
    {
        _hasLast = false;
        _remainder = 0;
    }

    /// <summary>Sets the play time (0 by default) and starts a new delta chain.</summary>
    public void Reset(TimeSpan playTime = default)
    {
        PlayTime = playTime;
        Pause();
    }
}
