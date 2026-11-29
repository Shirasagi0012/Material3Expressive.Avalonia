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
        ConnectScaffoldState(state);
        for (var i = 0; i < _panes.Length; i++)
            if (_panes[i].Child is AnimatedPane pane) pane.Connect(state, (Role)i);
        CommitRequestedValue();
    }

    private void CommitRequestedValue()
    {
        if (_implicitState is not { } state || state.TargetState == RequestedValue || _pendingValue is not null) return;
        _pendingValue = AnimationScope.Get(this).ScheduleFrameCommit(() =>
        {
            _pendingValue = null;
            if (state == _connected) _ = state.AnimateToAsync(RequestedValue);
        });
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
    internal void MeasureMotionTarget() => ArrangePanes(Bounds.Size, LayoutValue, null);

    private void ConnectScaffoldState(MutableThreePaneScaffoldState? state)
    {
        if (_connected == state) return;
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
        _backScope = AnimationScope.Get(this).CreateChild("Predictive back scale");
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
