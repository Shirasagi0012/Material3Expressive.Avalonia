// TextFieldDefaults.Container, IndicatorLineNode and animateBorderStrokeAsState.
// Fixed upstream sources in docs/upstream-baseline.json. Apache-2.0.
using Avalonia.Media;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using MotionSpring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

internal sealed class TextFieldContainerMotion
{
    private readonly AnimationChildScope _scope;
    private readonly Animatable<float> _thickness;
    private readonly Animatable<Color> _container, _indicator;
    private bool _wasEnabled;

    internal TextFieldContainerMotion(AnimationChildScope scope, bool enabled, float thickness,
        IBrush? background, IBrush? indicator, Action invalidate)
    {
        _scope = scope;
        _wasEnabled = enabled;
        _thickness = new(new FloatConverter(), thickness, VisibilityThresholds.Float);
        _container = new(new ColorConverter(), ColorOf(background), default);
        _indicator = new(new ColorConverter(), ColorOf(indicator), default);
        scope.SubscribeValue(_container, _ => invalidate());
        scope.SubscribeValue(_indicator, _ => invalidate());
        scope.SubscribeValue(_thickness, _ => invalidate());
    }

    internal float Thickness => _thickness.Value;
    internal IBrush? Background(IBrush? brush) => brush is ISolidColorBrush ? new SolidColorBrush(_container.Value) : brush;
    internal IBrush? Indicator(IBrush? brush) => brush is ISolidColorBrush ? new SolidColorBrush(_indicator.Value) : brush;
    private static Color ColorOf(IBrush? brush) => (brush as ISolidColorBrush)?.Color ?? Colors.Transparent;

    // Recomposition retargets the container and the outlined border. Disabled outline values
    // leave animateAsState, then re-enter initialized at the new targets on enable.
    internal void Update(bool outlined, bool enabled, float width, IBrush? background, IBrush? indicator,
        MotionSpring spatial, MotionSpring effects)
    {
        var snap = !enabled || !_wasEnabled;
        _wasEnabled = enabled;
        Retarget(_container, ColorOf(background), new SpringSpec<Color>(effects.DampingRatio, effects.Stiffness), false);
        if (!outlined) return;
        Retarget(_thickness, width, new SpringSpec<float>(spatial.DampingRatio, spatial.Stiffness, .01f), snap);
        Retarget(_indicator, ColorOf(indicator), new SpringSpec<Color>(effects.DampingRatio, effects.Stiffness), snap);
    }

    private void Retarget<T>(Animatable<T> value, T target, IAnimationSpec<T> spec, bool snap)
    {
        if (EqualityComparer<T>.Default.Equals(value.TargetValue, target) && (!snap || !value.IsRunning)) return;
        _ = _scope.Launch(async token =>
        {
            await value.StopAsync();
            if (token.IsCancellationRequested) return;
            if (snap) await value.SnapToAsync(target);
            else await value.AnimateToAsync(_scope, target, spec, cancellationToken: token);
        }, "TextField container");
    }

    // Filled IndicatorLineNode collects focus immediately, preserving the in-flight velocity.
    internal void UpdateFilledIndicator(bool enabled, float width, IBrush? indicator, MotionSpring spatial, MotionSpring effects)
    {
        var color = ColorOf(indicator);
        if (_indicator.TargetValue != color || !enabled && _indicator.IsRunning)
            _ = _scope.Launch(ct => _indicator.AnimateToAsync(_scope, color, enabled
                ? new SpringSpec<Color>(effects.DampingRatio, effects.Stiffness) : new SnapSpec<Color>(),
                cancellationToken: ct), "TextField indicator color");
        if (_thickness.TargetValue != width || !enabled && _thickness.IsRunning)
            _ = _scope.Launch(ct => _thickness.AnimateToAsync(_scope, width, enabled
                ? new SpringSpec<float>(spatial.DampingRatio, spatial.Stiffness, .01f) : new SnapSpec<float>(),
                cancellationToken: ct), "TextField indicator width");
    }
}
