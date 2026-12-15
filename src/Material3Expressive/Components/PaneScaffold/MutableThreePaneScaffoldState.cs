// Fixed ThreePaneScaffoldState.kt. Apache-2.0.
using System.ComponentModel;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

public sealed class MutableThreePaneScaffoldState : INotifyPropertyChanged
{
    private readonly SeekableTransitionState<ThreePaneScaffoldValue> _state;
    internal Transition<ThreePaneScaffoldValue> Transition { get; }
    private AnimationChildScope? _scope;
    private ThreePaneScaffold? _owner;
    private bool _predictive;
    private long _operation;
    private ThreePaneScaffoldValue? _measureTarget;
    public event PropertyChangedEventHandler? PropertyChanged;
    public ThreePaneScaffoldValue CurrentState => _state.CurrentState;
    public ThreePaneScaffoldValue TargetState => _state.TargetState;
    public float ProgressFraction => (float)_state.Fraction;
    /// <summary>The layout motion is complete at rest, even though the seekable fraction resets to zero.</summary>
    public float MotionProgress => CurrentState == TargetState ? 1f : ProgressFraction;
    public bool IsPredictiveBackInProgress
    {
        get => _predictive;
        private set
        {
            if (_predictive == value) return;
            _predictive = value;
            PropertyChanged?.Invoke(this, new(nameof(IsPredictiveBackInProgress)));
        }
    }

    public MutableThreePaneScaffoldState(ThreePaneScaffoldValue initialState)
    {
        _state = new(initialState);
        Transition = new(_state, label: "Three pane scaffold");
        Transition.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Transition.TargetState) && _measureTarget == TargetState && _measureTarget is not null)
            {
                _measureTarget = null;
                _owner?.MeasureMotionTarget();
            }
        };
        _state.PropertyChanged += (_, e) =>
        {
            var name = e.PropertyName == nameof(_state.Fraction) ? nameof(ProgressFraction) : e.PropertyName;
            if (name is nameof(CurrentState) or nameof(TargetState) or nameof(ProgressFraction))
            {
                PropertyChanged?.Invoke(this, new(name));
                PropertyChanged?.Invoke(this, new(nameof(MotionProgress)));
            }
        };
    }

    internal void Attach(ThreePaneScaffold owner)
    {
        if (_owner == owner) return;
        if (_owner is not null) throw new InvalidOperationException("A scaffold transition can drive one layout at a time.");
        _scope = AnimationScope.CreateAttachment(owner, "Three pane scaffold state");
        _owner = owner;
    }

    internal void Detach(ThreePaneScaffold owner)
    {
        if (_owner != owner) return;
        _scope?.Dispose();
        _scope = null;
        _owner = null;
    }

    public Task SnapToAsync(ThreePaneScaffoldValue target, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _operation++;
        IsPredictiveBackInProgress = false;
        return _state.SnapToAsync(target, cancellationToken);
    }

    public async Task SeekToAsync(float fraction, ThreePaneScaffoldValue? target = null, bool isPredictiveBackInProgress = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _operation++;
        IsPredictiveBackInProgress = isPredictiveBackInProgress;
        var destination = target ?? TargetState;
        if (_owner?.PrepareMotion(TargetState, destination) == true) _measureTarget = destination;
        if (_scope is { } scope) await _state.SeekToAsync(scope, destination, fraction, cancellationToken);
        else await _state.SeekToAsync(destination, fraction, cancellationToken);
    }

    public async Task AnimateToAsync(ThreePaneScaffoldValue? target = null, IFiniteAnimationSpec<double>? animationSpec = null,
        bool isPredictiveBackInProgress = false, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var operation = ++_operation;
        try
        {
            IsPredictiveBackInProgress = isPredictiveBackInProgress;
            var destination = target ?? TargetState;
            if (_owner?.PrepareMotion(TargetState, destination) == true) _measureTarget = destination;
            if (_scope is { } scope) await _state.AnimateToAsync(scope, destination, animationSpec, cancellationToken);
            else await _state.SnapToAsync(target ?? TargetState, cancellationToken);
        }
        finally
        {
            if (operation == _operation) IsPredictiveBackInProgress = false;
        }
    }
}
