// Fixed DeferredEnterExitTransition.kt. Apache-2.0.
using System.Diagnostics;
using Avalonia;
using Avalonia.Media;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

internal readonly record struct TransformValues(double? Alpha, double? Scale, Point? Origin, Vector? Offset, Color? Veil);

/// <summary>A single presentation's manual gesture and the values handed back at release.</summary>
internal sealed class MutableTransformState
{
    private readonly TransformScope _scope = new();
    private Lsq2VelocityTracker? _scale;
    private Lsq2VelocityTracker? _x;
    private Lsq2VelocityTracker? _y;
    private MutableTransform? _declaration;
    private ulong? _lastTime;

    internal EnterExitState? ReleasedTo { get; private set; }
    internal bool IsMutating => ReleasedTo is null;
    internal bool VeilMatchesParent { get; private set; }
    internal TransformValues Current { get; private set; }
    internal TransformValues Handoff { get; set; }
    internal AnimationVector? ScaleVelocity { get; private set; }
    internal AnimationVector? OffsetVelocity { get; private set; }

    internal void Evaluate(MutableTransform declaration, Size size,
        Func<RelativePoint, Point> originFraction, VectorConverter converter)
    {
        _declaration = declaration;
        VeilMatchesParent = declaration.VeilMatchParentSize;
        declaration.Evaluate(_scope, size);
        Current = new(_scope.ManualAlpha, _scope.ManualScale,
            _scope.ManualOrigin is { } origin ? originFraction(origin) : null,
            _scope.ManualOffset is { } offset ? converter.Project(offset) : null,
            _scope.ManualVeil);

        var time = declaration.Timestamp ?? (ulong)Stopwatch.GetElapsedTime(0).TotalMilliseconds;
        if (_lastTime == time) return;
        _lastTime = time;
        if (Current.Scale is { } scale)
            (_scale ??= new()).Add(time, (float)scale);
        if (Current.Offset is { } point)
        {
            (_x ??= new()).Add(time, (float)point.X);
            (_y ??= new()).Add(time, (float)point.Y);
        }
    }

    internal void Release(EnterExitState target)
    {
        ReleasedTo = target;
        ScaleVelocity = AnimationVector.From([_scale?.Calculate() ?? 0]);
        var provider = _declaration?.OffsetVelocityProvider;
        _declaration = null;
        var supplied = provider?.Invoke();
        if (supplied is { } velocity && double.IsFinite(velocity.X) && double.IsFinite(velocity.Y))
            OffsetVelocity = AnimationVector.From([velocity.X, velocity.Y]);
        else
            OffsetVelocity = AnimationVector.From([_x?.Calculate() ?? 0, _y?.Calculate() ?? 0]);
    }

    // Sustain manually changed properties even when the automatic declaration omits them.
    // The caller overlays the declared effects last, as in getHandoffEnter/getHandoffExit.
    internal EnterExitEffects HandoffEffects(bool entering)
    {
        var effects = new EnterExitEffects.Builder();
        if (Current.Alpha is { } alpha)
            effects.Fade = new(alpha, EnterExitEffects.Spring<double>());
        if (Current.Scale is { } scale)
            effects.Scale = new(scale, EnterExitEffects.Spring<double>(), RelativePoint.Center);
        if (Current.Offset is { } offset)
            effects.Slide = new(_ => offset, EnterExitEffects.Spring<Vector>());
        if (Current.Veil is { } veil)
        {
            var transparent = EnterExitEffects.Transparent(veil);
            effects.Veil = new(entering ? veil : transparent, entering ? transparent : veil,
                EnterExitEffects.Spring<Color>(), VeilMatchesParent);
        }
        return effects.Build();
    }
}
