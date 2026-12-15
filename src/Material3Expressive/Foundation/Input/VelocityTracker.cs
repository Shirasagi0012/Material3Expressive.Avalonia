namespace Material3Expressive.Foundation.Input;

// Fixed Compose Desktop Lsq2VelocityTracker / VelocityTracker1D (non-differential).
// Shared by Material draggable and scrollable hosts; input positions retain their caller units.
internal sealed class VelocityTracker
{
    private readonly ComposeAnimation.Runtime.Lsq2VelocityTracker _samples = new();
    private int _initialRootOrigin;

    // Draggable.kt preProcessVelocity: all MOVE samples, including those before touch
    // slop, use the root's screen displacement since DOWN. Drag deltas stay root-local.
    public void Begin(ulong time, float positionPx, int rootOriginPx)
    {
        _samples.Reset();
        _initialRootOrigin = rootOriginPx;
        _samples.Add(time, positionPx);
    }

    public void Move(ulong time, float positionPx, int rootOriginPx) =>
        _samples.Add(time, positionPx + (rootOriginPx - _initialRootOrigin));

    public void RepeatLast() => _samples.RepeatLast();
    public float Calculate(ulong releaseTime) => _samples.Calculate(releaseTime);
}
