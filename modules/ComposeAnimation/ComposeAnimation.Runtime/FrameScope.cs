namespace ComposeAnimation.Runtime;

/// <summary>
/// Intercepts one infinite effect or frame request. Await <paramref name="operation"/> once on the
/// owning UI thread to proceed, or return without invoking it to stop this operation. A delayed
/// policy should observe <paramref name="cancellationToken"/> when waiting.
/// </summary>
public delegate Task InfiniteAnimationPolicy(Func<Task> operation, CancellationToken cancellationToken);

/// <summary>
/// Where an animation run executes: the scope supplies its frames, lifetime and duration scale.
/// Runtime state objects (<see cref="Animatable{T}"/>, transitions) hold state only; each
/// run names the scope it runs in. The only implementation is ComposeAnimation's
/// <c>AnimationScope</c>; the constructor is internal so user code cannot derive from it.
/// </summary>
public abstract class FrameScope : IFrameWaitProvider
{
    internal FrameScope() { }

    /// <summary>Cancelled when the scope ends. Runs in this scope are cancelled with it.</summary>
    public abstract CancellationToken Lifetime { get; }

    /// <summary>
    /// Playback duration multiplier of the scope. Raw frame timestamps are unchanged; runs divide
    /// frame deltas by the effective scale (this value times the ancestors' and the host's), and 0
    /// snaps runs to their end.
    /// </summary>
    public abstract double DurationScale { get; set; }

    /// <summary>Optional policy inherited by child scopes. Set to null to inherit again.</summary>
    public abstract InfiniteAnimationPolicy? InfiniteAnimationPolicy { get; set; }

    /// <summary>
    /// Runs an infinite effect through the scope policy. Returns false when the policy skips the
    /// operation or the request is canceled. The callback must use the scope for its own work.
    /// </summary>
    public async Task<bool> RunInfiniteOperationAsync(Func<Task> operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        VerifyAccess();
        if (cancellationToken.IsCancellationRequested) return false;
        if (InfiniteAnimationPolicy is not { } policy)
        {
            await operation();
            return true;
        }

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Lifetime, cancellationToken);
        var token = stop.Token;
        var open = true;
        var invoked = false;
        try
        {
            await policy(() =>
            {
                if (!open || invoked) throw new InvalidOperationException("An infinite operation can only run once within its policy.");
                token.ThrowIfCancellationRequested();
                VerifyAccess();
                invoked = true;
                return operation();
            }, token);
            return invoked && !token.IsCancellationRequested;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return false; }
        finally { open = false; }
    }

    /// <summary>
    /// Waits for the window's next frame. Cancelled by <paramref name="cancellationToken"/> or when
    /// the scope ends. Not async: the continuation resumes inline inside the frame batch.
    /// </summary>
    public ValueTask<TimeSpan> NextFrameAsync(CancellationToken cancellationToken = default)
        => WaitFrameAsync(cancellationToken, null);

    /// <summary>
    /// Defers a commit to the next sampling batch. Returns false on caller/scope stop;
    /// genuine failures propagate. Await once; continuation runs inline on the frame's UI thread.
    /// </summary>
    public ValueTask<bool> WaitForNextFrameAsync(CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        var wait = new FrameCommitWait();
        Track(() =>
        {
            var run = new ClockAnimation(this, cancellationToken,
                (_, active) => active.Finish(), _ => { }, wait.Complete);
            run.Start();
            return run.Completion;
        });
        return wait.Task;
    }

    /// <summary>
    /// Registers a clock-driven operation. Return false after its final sample. The result
    /// reports completion or stop after cleanup; callback failures remain task failures.
    /// </summary>
    public Task<AnimationEndReason> RunFramesAsync(Func<TimeSpan, bool> onFrame, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(onFrame);
        VerifyAccess();
        return Track(() =>
        {
            var run = new ClockAnimation(this, cancellationToken,
                (frame, active) => { if (onFrame(frame)) active.RequestFrame(); else active.Finish(); }, _ => { });
            run.Start();
            return run.Completion;
        });
    }

    // ---- What runs need; internal so FrameScope stays minimal (stage 3, Q-A) ----

    /// <summary>The frame wait itself (no async layer). <paramref name="onFault"/> sees failures innermost first.</summary>
    internal abstract ValueTask<TimeSpan> WaitFrameAsync(CancellationToken cancellationToken, Action<Exception>? onFault);

    internal abstract FrameClock.Registration RegisterFrames(Action<TimeSpan> frame, Action<Exception> failure);

    /// <summary>The scale runs apply: the chain value times the host's attached value.</summary>
    internal abstract double EffectiveDurationScale { get; }

    /// <summary>Thread check plus "the scope has not ended" (<see cref="ObjectDisposedException"/>).</summary>
    internal abstract void VerifyAccess();

    /// <summary>True once the scope has started ending; new work must not start.</summary>
    internal abstract bool IsEnding { get; }

    /// <summary>Counts <paramref name="run"/> as an active run of this scope until it completes.</summary>
    internal abstract Task<T> Track<T>(Func<Task<T>> run);

    /// <inheritdoc cref="Track{T}(Func{Task{T}})"/>
    internal abstract Task Track(Func<Task> run);

    /// <summary>Reports a run failure that no awaiting caller observes.</summary>
    internal abstract void ReportRunFailure(Exception error);

    /// <summary>
    /// Calls <paramref name="changed"/> when the effective duration scale may have changed, until
    /// disposed or the scope ends. <paramref name="owner"/> is held weakly.
    /// </summary>
    internal abstract IDisposable RegisterPlaybackChanged<T>(T owner, Action<T> changed) where T : class;

    /// <summary>Lets frame-driven helpers wait through this scope (same as <see cref="WaitFrameAsync"/>).</summary>
    ValueTask<TimeSpan> IFrameWaitProvider.NextFrameAsync(CancellationToken cancellationToken, Action<Exception>? onFault)
        => WaitFrameAsync(cancellationToken, onFault);
}
