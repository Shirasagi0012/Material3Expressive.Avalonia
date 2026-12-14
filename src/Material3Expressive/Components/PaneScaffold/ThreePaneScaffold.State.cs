// Fixed PredictiveBackScaleState.kt. Apache-2.0.
using System.ComponentModel;
using Avalonia;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Layout;
using Avalonia.Controls;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

public abstract partial class ThreePaneScaffold
{
    public static readonly StyledProperty<MutableThreePaneScaffoldState?> ScaffoldStateProperty =
        AvaloniaProperty.Register<ThreePaneScaffold, MutableThreePaneScaffoldState?>(nameof(ScaffoldState));
    public MutableThreePaneScaffoldState? ScaffoldState { get => GetValue(ScaffoldStateProperty); set => SetValue(ScaffoldStateProperty, value); }
    private MutableThreePaneScaffoldState? _connected;
    private AnimationChildScope? _backScope;
    private Animatable<float>? _backScale;
    private MutableThreePaneScaffoldState? _implicitState;
    private ThreePaneScaffoldValue? _plainValue;
    private IDisposable? _pendingValue;
    private readonly PixelRect[] _paneBounds = new PixelRect[3];
    private readonly bool[] _wasLevitated = new bool[3];
    private Role? _focusDestination;
    private float _lastProgress;
    private readonly ScaleTransform _scale = new();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ObserveMarginRulers(true);
        InvalidateArrange();
        UpdateStateConnection();
    }

    private void UpdateStateConnection()
    {
        if (!this.IsAttachedToVisualTree()) return;
        var state = ScaffoldState;
        if (state is null && _panes.Any(s => s.Child is AnimatedPane))
            state = _implicitState ??= new(RequestedValue);
        else _implicitState = null;
        if (state != _connected) ConnectScaffoldState(state);
        if (state is null) _plainValue ??= RequestedValue;
        for (var i = 0; i < _panes.Length; i++)
            if (_panes[i].Child is AnimatedPane pane) pane.Connect(state, (Role)i);
        CommitRequestedValue();
    }

    private void CommitRequestedValue()
    {
        if (_pendingValue is not null || (_implicitState is null && _plainValue is null) || LayoutValue == RequestedValue) return;
        _pendingValue = this.ScheduleFrameCommit(() =>
        {
            _pendingValue = null;
            var target = RequestedValue;
            if (_implicitState is { } state) _ = state.AnimateToAsync(target);
            else if (_plainValue != target) ComposeLayout(target);
        });

        // ThreePaneScaffold.kt publishes the target from LaunchedEffect. With
        // no AnimatedPane there is no transition clock, but layout still reads
        // the target on the next frame. Keep simultaneous and consecutive
        // changes distinct without constructing a transition for plain slots.
        void ComposeLayout(ThreePaneScaffoldValue value)
        {
            _pendingValue = this.ScheduleFrameCommit(() =>
            {
                _pendingValue = null;
                _plainValue = value;
                InvalidateArrange();
                var target = RequestedValue;
                if (value != target) ComposeLayout(target);
            });
        }
    }

    internal bool PrepareMotion(ThreePaneScaffoldValue from, ThreePaneScaffoldValue to)
    {
        if (from == to || !_panes.Any(s => s.Child is AnimatedPane)) return false;
        var targets = new PixelRect[3];
        ArrangePanes(Bounds.Size, to, targets);
        var order = (FlowDirection == FlowDirection.RightToLeft ? PaneOrder.Reverse() : PaneOrder).ToArray();
        var motions = PaneMotions.Calculate(from, to, order);
        var density = LayoutHelper.GetLayoutScale(this);
        var width = Foundation.MathUtils.DipToPx((float)Bounds.Width, (float)density);
        foreach (var role in order)
        {
            if (_panes[(int)role].Child is not AnimatedPane pane) continue;
            pane.Visibility.IsVisible = from[role] != PaneAdaptedValue.Hidden || to[role] != PaneAdaptedValue.Hidden;
            var dx = PaneMotions.SlideOffset(role, order, motions, width, _paneBounds, targets);
            pane.ConfigureMotion(motions[(int)role], dx / density, density);
        }
        SelectScrim(to, Bounds.Size);
        return true;
    }

    // Entering content must receive its full target constraints before the seekable clock
    // reads TotalDuration. Compose obtains these during the target composition/layout pass.
    internal void MeasureMotionTarget()
    {
        ArrangePanes(Bounds.Size, LayoutValue, null);
        // A retained pane may have the same constraints. Avalonia can reuse the
        // slot's measurement while its inner transition still needs a layout pass.
        foreach (var slot in _panes.Append(_scrim))
        {
            var visibility = (slot.Child as AnimatedPane)?.Visibility ?? slot.Child as AnimatedVisibility;
            if (!slot.IsVisible || visibility?.IsContentPresent != true) continue;
            visibility.InvalidateMeasure();
            visibility.Measure(slot.Bounds.Size);
        }
    }

    private void ConnectScaffoldState(MutableThreePaneScaffoldState? state)
    {
        _plainValue = null;
        _pendingValue?.Dispose();
        _pendingValue = null;
        _focusDestination = null;
        if (_connected is { } old)
        {
            old.PropertyChanged -= StateChanged;
            old.Detach(this);
            _backScope?.Dispose();
            _backScope = null;
            _backScale = null;
            _layer.RenderTransform = null;
        }
        _connected = state;
        _lastProgress = 0;
        if (state is null) return;
        state.Attach(this);
        state.PropertyChanged += StateChanged;
        _backScope = AnimationScope.CreateAttachment(this, "Predictive back scale");
        var scale = _backScale = new(new FloatConverter(), 1f);
        scale.PropertyChanged += (_, _) => _scale.ScaleX = _scale.ScaleY = scale.Value;
        _scale.ScaleX = _scale.ScaleY = 1;
        _layer.RenderTransform = _scale;
        UpdateBackScale();
    }

    private void StateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MutableThreePaneScaffoldState.TargetState) or nameof(MutableThreePaneScaffoldState.CurrentState)
            or nameof(MutableThreePaneScaffoldState.ProgressFraction)) InvalidateArrange();
        if (e.PropertyName == nameof(MutableThreePaneScaffoldState.ProgressFraction)) UpdateBackScale();
    }

    private void UpdateBackScale()
    {
        if (_connected is not { } state || _backScope is null || _backScale is null) return;
        var progress = state.ProgressFraction;
        if (progress == _lastProgress) return;
        _lastProgress = progress;
        if (state.IsPredictiveBackInProgress)
        {
            const float min = .95f;
            const float delta = 1f - min;
            _ = _backScale.SnapToAsync(delta * delta / 2 / (progress + delta / 2) + min);
        }
        else _ = _backScale.AnimateToAsync(_backScope, 1);
    }
}
