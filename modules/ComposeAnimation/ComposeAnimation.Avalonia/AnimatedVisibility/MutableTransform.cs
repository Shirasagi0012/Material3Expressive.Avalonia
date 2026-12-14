// Fixed DeferredEnterExitTransition.kt. Apache-2.0.
using Avalonia;
using Avalonia.Media;

namespace ComposeAnimation;

/// <summary>
/// Manual effects while a <c>DeferredTransitionState&lt;T&gt;</c> has a pending target.
/// The callback receives the full measured content size in DIPs. Each presentation owns its
/// samples, so the same declaration can be used by more than one host.
/// </summary>
public sealed class MutableTransform
{
    private Action<TransformScope, Size> _block;

    public MutableTransform(Action<TransformScope, Size> block)
        => _block = block ?? throw new ArgumentNullException(nameof(block));

    /// <summary>Draw the manual veil on the parent, outside the content transform.</summary>
    public bool VeilMatchParentSize { get; init; }

    /// <summary>Optional velocity in DIPs per second. Evaluated once at release. Null uses the recorded gesture.</summary>
    public Func<Vector?>? OffsetVelocityProvider { get; init; }

    internal event Action? Changed;
    internal ulong? Timestamp { get; private set; }

    /// <summary>Replaces the callback and schedules a new layout sample.</summary>
    public void Update(Action<TransformScope, Size> block, ulong? timestampMilliseconds = null)
    {
        _block = block ?? throw new ArgumentNullException(nameof(block));
        Invalidate(timestampMilliseconds);
    }

    /// <summary>
    /// Requests a new sample after a captured variable changes. Use the same monotonic
    /// millisecond clock for the entire gesture, or omit timestamps to use the system clock.
    /// </summary>
    public void Invalidate(ulong? timestampMilliseconds = null)
    {
        Timestamp = timestampMilliseconds;
        Changed?.Invoke();
    }

    internal void Evaluate(TransformScope scope, Size size) => _block(scope, size);
}

/// <summary>Manual values for one deferred gesture. Unassigned effects keep their automatic values.</summary>
public sealed class TransformScope
{
    internal TransformScope() { }
    internal double? ManualAlpha { get; private set; }
    internal double? ManualScale { get; private set; }
    internal Vector? ManualOffset { get; private set; }
    internal RelativePoint? ManualOrigin { get; private set; }
    internal Color? ManualVeil { get; private set; }

    public double Alpha
    {
        get => ManualAlpha ?? 1;
        set => ManualAlpha = EnterExitEffects.Alpha(value);
    }

    public double Scale
    {
        get => ManualScale ?? 1;
        set => ManualScale = EnterExitEffects.Finite(value);
    }

    public RelativePoint TransformOrigin
    {
        get => ManualOrigin ?? RelativePoint.Center;
        set
        {
            EnterExitEffects.Finite(value.Point.X);
            EnterExitEffects.Finite(value.Point.Y);
            ManualOrigin = value;
        }
    }

    public Vector Offset
    {
        get => ManualOffset ?? default;
        set
        {
            EnterExitEffects.Finite(value.X);
            EnterExitEffects.Finite(value.Y);
            ManualOffset = value;
        }
    }

    public Color Veil
    {
        get => ManualVeil ?? default;
        set => ManualVeil = value;
    }
}
