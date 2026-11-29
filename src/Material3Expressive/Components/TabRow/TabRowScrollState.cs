// Foundation ScrollState and animateScrollBy at the fixed Material3 baseline.
using Avalonia;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

/// <summary>Runs on the UI thread. The scrollBy function returns the pixels consumed by this operation.</summary>
public delegate Task TabRowScrollOperation(Func<float, float> scrollBy, CancellationToken cancellationToken);

/// <summary>Logical start-relative position of a scrollable tab strip, in physical pixels.</summary>
public sealed class TabRowScrollState : AvaloniaObject, IScrollIndicatorState
{
    public static readonly DirectProperty<TabRowScrollState, int> ValueProperty =
        AvaloniaProperty.RegisterDirect<TabRowScrollState, int>(nameof(Value), state => state.Value);
    public static readonly DirectProperty<TabRowScrollState, int> MaxValueProperty =
        AvaloniaProperty.RegisterDirect<TabRowScrollState, int>(nameof(MaxValue), state => state.MaxValue);
    public static readonly DirectProperty<TabRowScrollState, int> ViewportSizeProperty =
        AvaloniaProperty.RegisterDirect<TabRowScrollState, int>(nameof(ViewportSize), state => state.ViewportSize);

    public static readonly DirectProperty<TabRowScrollState, bool> CanScrollForwardProperty =
        AvaloniaProperty.RegisterDirect<TabRowScrollState, bool>(nameof(CanScrollForward), state => state.CanScrollForward);
    public static readonly DirectProperty<TabRowScrollState, bool> CanScrollBackwardProperty =
        AvaloniaProperty.RegisterDirect<TabRowScrollState, bool>(nameof(CanScrollBackward), state => state.CanScrollBackward);
    public static readonly DirectProperty<TabRowScrollState, bool> IsScrollInProgressProperty =
        AvaloniaProperty.RegisterDirect<TabRowScrollState, bool>(nameof(IsScrollInProgress), state => state.IsScrollInProgress);
    public static readonly DirectProperty<TabRowScrollState, bool> LastScrolledForwardProperty =
        AvaloniaProperty.RegisterDirect<TabRowScrollState, bool>(nameof(LastScrolledForward), state => state.LastScrolledForward);
    public static readonly DirectProperty<TabRowScrollState, bool> LastScrolledBackwardProperty =
        AvaloniaProperty.RegisterDirect<TabRowScrollState, bool>(nameof(LastScrolledBackward), state => state.LastScrolledBackward);

    private int _value, _maxValue = int.MaxValue, _viewportSize;
    private float _fraction;
    private readonly MutatorMutex _mutations = new();
    private MutatePriority _priority;
    private bool _scrolling, _forward, _backward;

    public TabRowScrollState() { }
    public TabRowScrollState(int initial) => _value = initial;
    public int Value => _value;
    public int MaxValue => _maxValue;
    public int ViewportSize => _viewportSize;

    int IScrollIndicatorState.ScrollOffset => Value;
    public int ContentSize { get; private set; }
    public event EventHandler? MetricsChanged;

    /// <summary>Publishes paired drag interactions from a scrollable tab strip using this state.</summary>
    public MaterialInteractionSource InteractionSource { get; } = new();

    public bool CanScrollForward => Value < MaxValue;
    public bool CanScrollBackward => Value > 0;
    public bool IsScrollInProgress => _scrolling;
    public bool LastScrolledForward => _forward;
    public bool LastScrolledBackward => _backward;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty) MetricsChanged?.Invoke(this, EventArgs.Empty);
        if (change.Property != ValueProperty && change.Property != MaxValueProperty) return;
        var oldValue = change.Property == ValueProperty ? change.GetOldValue<int>() : Value;
        var oldMax = change.Property == MaxValueProperty ? change.GetOldValue<int>() : MaxValue;
        if ((oldValue < oldMax) != CanScrollForward) RaisePropertyChanged(CanScrollForwardProperty, !CanScrollForward, CanScrollForward);
        if ((oldValue > 0) != CanScrollBackward) RaisePropertyChanged(CanScrollBackwardProperty, !CanScrollBackward, CanScrollBackward);
    }

    internal void SetLayout(int contentSize, int viewportSize)
    {
        var changed = ContentSize != contentSize || ViewportSize != viewportSize;
        ContentSize = contentSize;
        var maxValue = Math.Max(0, contentSize - viewportSize);
        SetAndRaise(MaxValueProperty, ref _maxValue, maxValue);
        SetAndRaise(ViewportSizeProperty, ref _viewportSize, viewportSize);
        if (Value > maxValue) SetAndRaise(ValueProperty, ref _value, maxValue);
        else if (changed) MetricsChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void SetViewportOffset(int pixels)
    {
        if (pixels == Value) return;
        _fraction = 0;
        var consumed = pixels - Value;
        SetAndRaise(ValueProperty, ref _value, pixels);
        RecordDirection(consumed);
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

    private void RecordDirection(float consumed)
    {
        SetAndRaise(LastScrolledForwardProperty, ref _forward, consumed > 0);
        SetAndRaise(LastScrolledBackwardProperty, ref _backward, consumed < 0);
    }

    private float Consume(float delta)
    {
        if (float.IsNaN(delta)) return 0;
        var consumed = DispatchRawDelta(delta);
        RecordDirection(consumed);
        return consumed;
    }

    /// <summary>Runs a scroll operation with exclusive access until the callback completes.</summary>
    public Task ScrollAsync(TabRowScrollOperation scroll,
        MutatePriority priority = MutatePriority.Default, CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(scroll);
        cancellationToken.ThrowIfCancellationRequested();
        return _mutations.MutateAsync(async token =>
        {
            _priority = priority;
            SetAndRaise(IsScrollInProgressProperty, ref _scrolling, true);
            var active = true;
            try
            {
                await scroll(ScrollBy, token);
                token.ThrowIfCancellationRequested();
                return true;
            }
            finally
            {
                active = false;
                _priority = MutatePriority.Default;
                SetAndRaise(IsScrollInProgressProperty, ref _scrolling, false);
            }

            float ScrollBy(float pixels)
            {
                VerifyAccess();
                token.ThrowIfCancellationRequested();
                if (!active) throw new InvalidOperationException("The scroll operation has ended.");
                return Consume(pixels);
            }
        }, priority, cancellationToken);
    }

    /// <summary>Consumes a relative distance in pixels at default mutation priority.</summary>
    public async Task<float> ScrollByAsync(float pixels, CancellationToken cancellationToken = default)
    {
        var consumed = 0f;
        await ScrollAsync((scrollBy, _) => { consumed = scrollBy(pixels); return Task.CompletedTask; },
            cancellationToken: cancellationToken);
        return consumed;
    }

    /// <summary>Stops an operation of equal or lower priority after its cleanup finishes.</summary>
    public Task StopScrollAsync(MutatePriority priority = MutatePriority.Default, CancellationToken cancellationToken = default) =>
        ScrollAsync((_, _) => Task.CompletedTask, priority, cancellationToken);

    /// <summary>Immediately interrupts default-priority motion and jumps. Returns the consumed distance.</summary>
    public float ScrollTo(int value)
    {
        VerifyAccess();
        if (_scrolling && _priority > MutatePriority.Default) return 0;
        _mutations.CancelCurrent();
        return Consume((float)(value - Value));
    }

    /// <summary>Animates on the caller's clock. Returns false if interrupted, canceled or the scope ends.</summary>
    public async Task<bool> AnimateScrollToAsync(int value, FrameScope scope, IAnimationSpec<float>? animationSpec = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await AnimateScrollByAsync((float)(value - Value), scope, animationSpec, cancellationToken);
            return true;
        }
        catch (OperationCanceledException) { return false; }
    }

    /// <summary>Animates a relative distance in pixels and returns the distance actually consumed.</summary>
    public async Task<float> AnimateScrollByAsync(float pixels, FrameScope scope, IAnimationSpec<float>? animationSpec = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, scope.Lifetime);
        var previous = 0f;
        await ScrollAsync(async (scrollBy, token) =>
        {
            var animation = new Animatable<float>(new FloatConverter(), 0f, VisibilityThresholds.Float);
            var result = await animation.AnimateToAsync(scope, pixels, animationSpec,
                block: frame => previous += scrollBy(frame.Value - previous), cancellationToken: token);
            if (result.EndReason != AnimationEndReason.Finished) throw new OperationCanceledException(token);
        }, cancellationToken: lifetime.Token);
        return previous;
    }

    internal bool PreventsUserInput => _scrolling && _priority == MutatePriority.PreventUserInput;
    internal void Stop() { if (!PreventsUserInput) _mutations.CancelCurrent(); }
}
