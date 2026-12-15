namespace ComposeAnimation;

// A local target can be captured for this frame while another write is already
// queued for the next one. Cancel invalidates both on disconnect or scope change.
internal sealed class FrameTarget<T>(Action<T> commit, Action<Exception, bool> reject) : IAnimatedStateCommit
{
    private AnimatedStateCoordinator? _queue;
    private int _epoch;
    private T _requested = default!;
    internal bool Captured { get; private set; }
    internal bool Pending => _queue is not null || Captured;

    internal void Schedule(AnimationScope scope, T value)
    {
        _requested = value;
        _queue ??= AnimatedStateCoordinator.Get(scope, AnimationCommitPhase.AfterFrame);
        _queue.Schedule(this);
    }

    internal void Cancel()
    {
        _queue?.Remove(this);
        _queue = null;
        _requested = default!;
        Captured = false;
        _epoch++;
    }

    public Action CaptureCommit()
    {
        var target = _requested;
        var epoch = _epoch;
        _requested = default!;
        _queue = null;
        Captured = true;
        return () =>
        {
            if (epoch != _epoch) return;
            Captured = false;
            try { commit(target); }
            catch (Exception error) { reject(error, true); }
        };
    }

    public void RejectCommitFrame(Exception error, bool report) => reject(error, report);
}
