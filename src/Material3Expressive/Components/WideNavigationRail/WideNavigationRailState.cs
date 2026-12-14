using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

public enum WideNavigationRailValue { Collapsed, Expanded }

/// <summary>Hoisted expansion state. Animated operations require a mounted rail; SnapToAsync can seed an unmounted state.</summary>
public sealed class WideNavigationRailState : AvaloniaObject, IWideNavigationRailState
{
    public static readonly DirectProperty<WideNavigationRailState, WideNavigationRailValue> TargetValueProperty =
        AvaloniaProperty.RegisterDirect<WideNavigationRailState, WideNavigationRailValue>(nameof(TargetValue), state => state.TargetValue);
    public static readonly DirectProperty<WideNavigationRailState, WideNavigationRailValue> CurrentValueProperty =
        AvaloniaProperty.RegisterDirect<WideNavigationRailState, WideNavigationRailValue>(nameof(CurrentValue), state => state.CurrentValue);
    public static readonly DirectProperty<WideNavigationRailState, bool> IsAnimatingProperty =
        AvaloniaProperty.RegisterDirect<WideNavigationRailState, bool>(nameof(IsAnimating), state => state.IsAnimating);

    private WideNavigationRailValue _targetValue, _currentValue;
    private bool _isAnimating;
    private readonly Foundation.Motion.StateAnimationHost _host = new("Wide rail state", allowWindowTransfer: true);
    private Animatable<float>? _animation;
    private SpringSpec<float>? _spec;

    public WideNavigationRailState() : this(WideNavigationRailValue.Collapsed) { }
    public WideNavigationRailState(WideNavigationRailValue initialValue) => _targetValue = _currentValue = initialValue;
    public WideNavigationRailValue TargetValue => _targetValue;
    public WideNavigationRailValue CurrentValue => _currentValue;
    public new bool IsAnimating => _isAnimating;

    public Task ExpandAsync(CancellationToken cancellationToken = default) => AnimateAsync(WideNavigationRailValue.Expanded, cancellationToken);
    public Task CollapseAsync(CancellationToken cancellationToken = default) => AnimateAsync(WideNavigationRailValue.Collapsed, cancellationToken);
    public Task ToggleAsync(CancellationToken cancellationToken = default) =>
        AnimateAsync(TargetValue == WideNavigationRailValue.Expanded ? WideNavigationRailValue.Collapsed : WideNavigationRailValue.Expanded, cancellationToken);

    public Task SnapToAsync(WideNavigationRailValue targetValue, CancellationToken cancellationToken = default)
    {
        Dispatcher.UIThread.VerifyAccess();
        cancellationToken.ThrowIfCancellationRequested();
        if (_host.Scope is not { } scope || scope.Lifetime.IsCancellationRequested || _animation is null)
        {
            SetAndRaise(TargetValueProperty, ref _targetValue, targetValue);
            SetAndRaise(CurrentValueProperty, ref _currentValue, targetValue);
            return Task.CompletedTask;
        }
        return scope.Launch(async lifetime =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime, cancellationToken);
            await _animation.SnapToAsync(targetValue == WideNavigationRailValue.Expanded ? 1f : 0f, linked.Token);
        }, "Wide rail state snap");
    }

    private Task AnimateAsync(WideNavigationRailValue targetValue, CancellationToken cancellationToken)
    {
        Dispatcher.UIThread.VerifyAccess();
        cancellationToken.ThrowIfCancellationRequested();
        var scope = _host.Scope is { } active && !active.Lifetime.IsCancellationRequested && _animation is not null ? active
            : throw new InvalidOperationException(_host.Primary is null
                ? "Mount a WideNavigationRail before animating its state. Use the constructor or SnapToAsync for an initial value."
                : "WideNavigationRail motion configuration is not ready. Provide a valid StateAnimation before requesting an animated state change.");
        return scope.Launch(async lifetime =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime, cancellationToken);
            await _animation!.AnimateToAsync(scope, targetValue == WideNavigationRailValue.Expanded ? 1f : 0f, _spec!, cancellationToken: linked.Token);
        }, "Wide rail state");
    }

    internal void Attach(WideNavigationRail owner, Foundation.Motion.SpringSpec spec)
    {
        _host.Attach(owner);
        Configure(owner, spec);
    }

    internal void Configure(WideNavigationRail owner, Foundation.Motion.SpringSpec spec)
    {
        if (_host.Primary != owner || _animation is not null || spec.Stiffness <= 0) return;
        _animation = new Animatable<float>(new FloatConverter(), TargetValue == WideNavigationRailValue.Expanded ? 1f : 0f, VisibilityThresholds.Float);
        _spec = new SpringSpec<float>(spec.DampingRatio, spec.Stiffness, 0.01f);
        _animation.PropertyChanged += OnAnimationChanged;
        Refresh();
    }

    internal void Detach(Control owner)
    {
        if (_host.Detach(owner))
        {
            if (_animation is not null) _animation.PropertyChanged -= OnAnimationChanged;
            _animation = null;
            SetAndRaise(IsAnimatingProperty, ref _isAnimating, false);
        }
        // A new window resumes the saved target with its own theme. If the first
        // consumer never had a valid spec, the next one can supply it even in the same window.
        if (_host.Primary is WideNavigationRail next) Configure(next, next.StateAnimation);
    }

    private void OnAnimationChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        if (_animation is not { } animation) return;
        // WideNavigationRailStateImpl maps every value other than exactly 1 to Collapsed,
        // including an overshooting spatial spring.
        SetAndRaise(TargetValueProperty, ref _targetValue, animation.TargetValue == 1f ? WideNavigationRailValue.Expanded : WideNavigationRailValue.Collapsed);
        SetAndRaise(CurrentValueProperty, ref _currentValue, animation.Value == 1f ? WideNavigationRailValue.Expanded : WideNavigationRailValue.Collapsed);
        SetAndRaise(IsAnimatingProperty, ref _isAnimating, animation.IsRunning);
    }
}

