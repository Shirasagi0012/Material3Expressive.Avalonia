// Foundation ScrollState and animateScrollBy at the fixed Material3 baseline.
using Avalonia;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

/// <summary>Logical start-relative position of a scrollable tab strip, in physical pixels.</summary>
public sealed class TabRowScrollState : AvaloniaObject
{
    public static readonly DirectProperty<TabRowScrollState, int> ValueProperty =
        AvaloniaProperty.RegisterDirect<TabRowScrollState, int>(nameof(Value), state => state.Value);
    public static readonly DirectProperty<TabRowScrollState, int> MaxValueProperty =
        AvaloniaProperty.RegisterDirect<TabRowScrollState, int>(nameof(MaxValue), state => state.MaxValue);
    public static readonly DirectProperty<TabRowScrollState, int> ViewportSizeProperty =
        AvaloniaProperty.RegisterDirect<TabRowScrollState, int>(nameof(ViewportSize), state => state.ViewportSize);

    private int _value, _maxValue = int.MaxValue, _viewportSize;
    private float _fraction;
    private CancellationTokenSource? _animation;

    public TabRowScrollState() { }
    public TabRowScrollState(int initial) => _value = initial;
    public int Value => _value;
    public int MaxValue => _maxValue;
    public int ViewportSize => _viewportSize;

    internal void SetLayout(int maxValue, int viewportSize)
    {
        SetAndRaise(MaxValueProperty, ref _maxValue, maxValue);
        SetAndRaise(ViewportSizeProperty, ref _viewportSize, viewportSize);
        if (Value > maxValue) SetAndRaise(ValueProperty, ref _value, maxValue);
    }

    internal void SetViewportOffset(int pixels)
    {
        if (pixels == Value) return;
        _fraction = 0;
        SetAndRaise(ValueProperty, ref _value, pixels);
    }

    /// <summary>Applies a physical pixel delta, retaining fractional consumption between calls.</summary>
    public float DispatchRawDelta(float delta)
    {
        VerifyAccess();
        var absolute = Value + delta + _fraction;
        var bounded = Math.Clamp(absolute, 0f, MaxValue);
        var consumed = bounded - Value;
        // JVM fastRoundToInt saturates at Int.MAX_VALUE, including before the first measure.
        var integer = int.CreateSaturating(Math.Floor((double)consumed + .5));
        _fraction = consumed - integer;
        SetAndRaise(ValueProperty, ref _value, Value + integer);
        return bounded == absolute ? delta : consumed;
    }

    /// <summary>Cancels current motion and jumps to a pixel position. Returns the consumed distance.</summary>
    public float ScrollTo(int value)
    {
        VerifyAccess();
        Stop();
        return DispatchRawDelta((float)(value - Value));
    }

    /// <summary>Animates on the caller's clock. Returns false if interrupted, canceled or the scope ends.</summary>
    public async Task<bool> AnimateScrollToAsync(int value, FrameScope scope, IAnimationSpec<float>? animationSpec = null,
        CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(scope);
        if (cancellationToken.IsCancellationRequested || scope.Lifetime.IsCancellationRequested) return false;
        Stop();
        using var run = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _animation = run;
        var previous = 0f;
        var animation = new Animatable<float>(new FloatConverter(), 0f, VisibilityThresholds.Float);
        try
        {
            var result = await animation.AnimateToAsync(scope, (float)(value - Value), animationSpec,
                block: frame => previous += DispatchRawDelta(frame.Value - previous), cancellationToken: run.Token);
            return result.EndReason == AnimationEndReason.Finished;
        }
        finally
        {
            if (ReferenceEquals(_animation, run)) _animation = null;
        }
    }

    internal void Stop() => _animation?.Cancel();
}
