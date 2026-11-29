// Fixed PredictiveBackScaleState.kt. Apache-2.0.
using System.ComponentModel;
using Avalonia;
using Avalonia.Media;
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
    private float _lastProgress;
    private readonly ScaleTransform _scale = new();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ConnectScaffoldState(ScaffoldState);
    }

    private void ConnectScaffoldState(MutableThreePaneScaffoldState? state)
    {
        if (_connected == state) return;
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
        if (e.PropertyName == nameof(MutableThreePaneScaffoldState.TargetState)) InvalidateArrange();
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
