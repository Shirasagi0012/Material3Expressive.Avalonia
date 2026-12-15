using SmoothScroll.Avalonia.Interaction;
using System.Diagnostics;
using Avalonia;
using Avalonia.Media;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using SmoothScroll.Avalonia.Composition;

namespace Material3Expressive.Components;

// Values resolved on the UI thread. No controls, bindings or application callbacks cross
// this boundary. The running participant and its animation evaluators belong to the compositor.
internal readonly record struct AppBarSpring(double Damping, double Stiffness, float Threshold)
{
    internal static bool TryRead(IAnimationSpec<float>? spec, out AppBarSpring? result)
    {
        result = spec is SpringSpec<float> spring
            ? new(spring.DampingRatio, spring.Stiffness, spring.VisibilityThreshold)
            : null;
        return spec is null || spec.GetType() == typeof(SpringSpec<float>);
    }

    internal SpringSpec<float> Create() => new(Damping, Stiffness, Threshold);
}

internal readonly record struct AppBarScrollConfiguration(
    TopAppBarScrollMode? TopKind,
    double TopRange,
    double BottomRange,
    double Density,
    bool TopEnabled,
    bool BottomEnabled,
    bool SuppressBottomLayout,
    bool ContentAtStart,
    bool TwoRows,
    Color BaseColor,
    Color ScrolledColor,
    AppBarSpring? TopSnap,
    AppBarSpring? BottomSnap,
    AppBarSpring ColorSpring,
    double ExpandedViewport,
    bool Search = false,
    bool ReverseSearch = false,
    double? TopAnimationScale = null,
    bool OverscrollEnabled = false);

internal readonly record struct AppBarScrollSnapshot(
    long Generation,
    long Sequence,
    double TopCollapsed,
    double BottomHidden,
    double TopContentOffset,
    double BottomContentOffset,
    double BodyOffset,
    double Viewport);

internal sealed class AppBarScrollParticipant : IScrollMovementParticipant
{
    private AppBarScrollConfiguration _config;
    private readonly CompositionVector3OutputWriter _offsets, _appearance;
    private readonly CompositionColorOutputWriter _color;
    private readonly Action<AppBarScrollSnapshot> _publish;
    private double _top, _bottom, _topContent, _bottomContent, _body;
    private long _generation, _sequence;
    private TargetBasedAnimation<float>? _topSnap, _bottomSnap;
    private double _topSnapScale, _bottomSnapScale;
    private TargetBasedAnimation<Color>? _colorAnimation;
    private Color _paintedColor, _targetColor;
    private long _colorStarted;
    private double _lastDirection;
    private bool _detached;
    private static readonly ColorConverter Colors = new();

    internal AppBarScrollParticipant(
        AppBarScrollConfiguration config,
        AppBarScrollSnapshot initial,
        CompositionVector3OutputWriter offsets,
        CompositionVector3OutputWriter appearance,
        CompositionColorOutputWriter color,
        Action<AppBarScrollSnapshot> publish)
    {
        _config = config;
        _offsets = offsets;
        _appearance = appearance;
        _color = color;
        _publish = publish;
        _paintedColor = _targetColor = config.BaseColor;
        SetState(initial);
    }

    internal void Configure(AppBarScrollConfiguration config)
    {
        if (_config.TopRange != config.TopRange || _config.TopKind != config.TopKind ||
            (!config.Search && _config.TopEnabled != config.TopEnabled) || _config.TopSnap != config.TopSnap ||
            _config.Search != config.Search || _config.ReverseSearch != config.ReverseSearch)
            _topSnap = null;
        if (_config.BottomRange != config.BottomRange || _config.BottomEnabled != config.BottomEnabled ||
            _config.BottomSnap != config.BottomSnap)
            _bottomSnap = null;
        _config = config;
        if (!config.Search) _top = Math.Clamp(_top, 0, config.TopRange);
        _bottom = Math.Clamp(_bottom, 0, config.BottomRange);
        Output();
    }

    internal void SetState(AppBarScrollSnapshot state)
    {
        _generation = state.Generation;
        _top = _config.Search ? state.TopCollapsed : Math.Clamp(state.TopCollapsed, 0, _config.TopRange);
        _bottom = Math.Clamp(state.BottomHidden, 0, _config.BottomRange);
        _topContent = state.TopContentOffset;
        _bottomContent = state.BottomContentOffset;
        _body = state.BodyOffset;
        _topSnap = _bottomSnap = null;
        Output();
    }

    public double PreScroll(in ScrollMovementContext context)
    {
        _topSnap = _bottomSnap = null;
        _lastDirection = context.Delta;
        if (!_config.TopEnabled || _config.TopKind is null or TopAppBarScrollMode.Pinned ||
            _config.TopKind == TopAppBarScrollMode.ExitUntilCollapsed && context.Delta < 0)
            return 0;
        var old = _top;
        _top = Math.Clamp(_top + context.Delta, 0, _config.TopRange);
        // SearchBar.kt consumes the whole input when its clamped offset changes, and
        // always returns zero in reverse layout. Keep this distinct from ordinary bars.
        if (_config.Search)
            return !_config.ReverseSearch && old != _top ? context.Delta : 0;
        // Unlike Compose's whole-input return at the edge, account for actual movement.
        // The rest goes to the body in this same transaction (the approved SmoothScroll path).
        return _top - old;
    }

    public double PostScroll(in ScrollMovementContext context, double selfConsumed)
    {
        if (_config.BottomEnabled)
        {
            _bottomContent -= selfConsumed;
            _bottom = Math.Clamp(_bottom + selfConsumed, 0, _config.BottomRange);
        }

        if (!_config.TopEnabled)
            return 0;
        if (_config.Search)
        {
            if (_config.ReverseSearch && context.Delta < 0)
            {
                _top = Math.Clamp(_top + context.Delta, 0, _config.TopRange);
                _topContent = (float)_topContent - (float)context.Delta;
                return context.Delta;
            }
            if (!_config.ReverseSearch)
            {
                _top = Math.Clamp(_top + selfConsumed, 0, _config.TopRange);
                _topContent = (float)_topContent - (float)selfConsumed;
            }
            return 0;
        }
        _topContent -= selfConsumed;
        if (_config.TopKind != TopAppBarScrollMode.ExitUntilCollapsed || context.Delta >= 0)
            return 0;
        var old = _top;
        _top = Math.Clamp(_top + context.Delta, 0, _config.TopRange);
        return _top - old;
    }

    public bool SupportsZoom => true;
    public bool SupportsOverscroll => _config.OverscrollEnabled;

    public ScrollBounds GetVerticalBounds(in ScrollMovementContext context) =>
        context.ScaledExtent is { } height
            ? new(0, Math.Max(0, height - LiveViewport))
            : new(context.Minimum, context.Maximum);
    private double LiveViewport =>
        Math.Max(0, _config.ExpandedViewport + Quantize(_top) + (_config.SuppressBottomLayout ? 0 : Quantize(_bottom)));

    public void OnScrollCompleted(in ScrollMovementResult result)
    {
        _body = result.Position;
        Output();
    }

    public void OnPositionChanged(double position)
    {
        // Absolute positioning and a live-range clamp update the mirror without inventing
        // pre/post consumption. In particular, bar-only snap can change the body maximum.
        _body = position;
        Output();
    }

    public void OnIdle(ScrollMovementSource source)
    {
        // Releasing a reverse gesture away from the start must not erase accumulated
        // content displacement (or the pinned bar's overlap). Reset only at the boundary.
        if (_lastDirection < 0 && _body <= 1e-7)
        {
            if (!_config.Search) _topContent = 0;
            if (_bottom == 0 || _bottom == _config.BottomRange)
                _bottomContent = 0;
        }

        _topSnapScale = _config.TopAnimationScale ?? _config.Density;
        _bottomSnapScale = _config.Density;
        _topSnap = StartSnap(
            _top,
            _config.TopRange,
            TopFraction,
            _config.TopEnabled && _config.TopKind != TopAppBarScrollMode.Pinned ? _config.TopSnap : null,
            _topSnapScale);
        _bottomSnap = StartSnap(
            _bottom,
            _config.BottomRange,
            AppBarFractions.Collapsed((float)(_bottom * _config.Density), (float)(_config.BottomRange * _config.Density)),
            _config.BottomEnabled ? _config.BottomSnap : null,
            _bottomSnapScale);
        Output();
    }

    // Evaluate the same Float values that the UI mirror publishes. Search
    // keeps its state in DIP even when the default animation uses pixels.
    private double TopStateScale => _config.Search ? 1 : _config.Density;
    private float TopFraction => AppBarFractions.Collapsed((float)(_top * TopStateScale), (float)(_config.TopRange * TopStateScale));

    private static TargetBasedAnimation<float>? StartSnap(double position, double range, float fraction, AppBarSpring? spring, double density)
    {
        if (spring is null || range <= 0 || position >= range || AppBarFractions.IsSettled(fraction))
            return null;
        // Existing AppBar animation specs and their visibility threshold are physical-pixel
        // quantities. Keep the evaluator in those units; only the scroll protocol uses DIP.
        return new(
            spring.Value.Create(),
            new FloatConverter(),
            (float)(position * density),
            AppBarFractions.SnapTarget(fraction, (float)(range * density)));
    }

    public bool OnFrame(double elapsedSeconds)
    {
        var time = TimeSpan.FromSeconds(elapsedSeconds);
        if (_topSnap is { } top)
        {
            // The evaluator keeps its starting units for its whole lifetime. A density
            // change affects drawing quantization, not the physical-to-DIP conversion
            // of an already running spring (matching SearchBar's direct settle path).
            _top = Math.Clamp(top.GetValue(time) / _topSnapScale, 0, _config.TopRange);
            if (top.IsFinished(time))
                _topSnap = null;
        }

        if (_bottomSnap is { } bottom)
        {
            _bottom = Math.Clamp(bottom.GetValue(time) / _bottomSnapScale, 0, _config.BottomRange);
            if (bottom.IsFinished(time))
                _bottomSnap = null;
        }

        Output();
        return _topSnap is { } || _bottomSnap is { } || _colorAnimation is { };
    }

    public void OnCancelled()
    {
        _topSnap = _bottomSnap = null;
        _colorAnimation = null;
    }

    public void Detach()
    {
        _detached = true;
        OnCancelled();
    }

    private double Quantize(double value) =>
        -MathUtils.RoundToInt(-value * _config.Density) / _config.Density;

    private void Output()
    {
        if (_detached)
            return;
        var fraction = TopFraction;
        _offsets.SetValue(new Vector3D(Quantize(_top), _config.SuppressBottomLayout ? 0 : Quantize(_bottom), _body));
        var (small, expanded) = TopAppBarAppearance.TitleOpacities(_config.TwoRows, fraction);
        _appearance.SetValue(new Vector3D(small, expanded, fraction));
        var overlap = AppBarFractions.Overlapped(
            (float)(-_config.TopRange * TopStateScale), (float)(_topContent * TopStateScale), _config.ContentAtStart);
        var target = TopAppBarAppearance.ContainerColor(
            _config.TwoRows, fraction, overlap, _config.BaseColor, _config.ScrolledColor);
        if (_config.TwoRows)
            _paintedColor = _targetColor = target;
        else
        {
            if (target != _targetColor)
            {
                _targetColor = target;
                _colorStarted = Stopwatch.GetTimestamp();
                // Same default effects spring as the existing single-row chrome.
                var spring = _config.ColorSpring;
                _colorAnimation = new(new SpringSpec<Color>(spring.Damping, spring.Stiffness), Colors, _paintedColor, target);
            }

            if (_colorAnimation is { } animation)
            {
                var time = Stopwatch.GetElapsedTime(_colorStarted);
                _paintedColor = animation.GetValue(time);
                if (animation.IsFinished(time))
                    _colorAnimation = null;
            }
        }

        _color.SetValue(_paintedColor);
        _publish(new(_generation, ++_sequence, _top, _bottom, _topContent, _bottomContent, _body, LiveViewport));
    }
}
