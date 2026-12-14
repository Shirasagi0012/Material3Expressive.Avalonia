// NavigationSuiteScaffold.kt / NavigationSuiteScaffoldStateImpl. Apache-2.0.
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

public enum NavigationSuiteScaffoldValue { Visible, Hidden }

public interface INavigationSuiteScaffoldState : INotifyPropertyChanged
{
    bool IsAnimating { get; }
    NavigationSuiteScaffoldValue CurrentValue { get; }
    NavigationSuiteScaffoldValue TargetValue { get; }
    Task HideAsync(CancellationToken cancellationToken = default);
    Task ShowAsync(CancellationToken cancellationToken = default);
    Task ToggleAsync(CancellationToken cancellationToken = default);
    Task SnapToAsync(NavigationSuiteScaffoldValue value, CancellationToken cancellationToken = default);
}

public sealed class NavigationSuiteScaffoldState : AvaloniaObject, INavigationSuiteScaffoldState
{
    internal static readonly SpringSpec<float> AnimationSpec = new(.9f, 700f);
    public static readonly DirectProperty<NavigationSuiteScaffoldState, bool> IsAnimatingProperty =
        AvaloniaProperty.RegisterDirect<NavigationSuiteScaffoldState, bool>(nameof(IsAnimating), s => s.IsAnimating);
    public static readonly DirectProperty<NavigationSuiteScaffoldState, NavigationSuiteScaffoldValue> CurrentValueProperty =
        AvaloniaProperty.RegisterDirect<NavigationSuiteScaffoldState, NavigationSuiteScaffoldValue>(nameof(CurrentValue), s => s.CurrentValue);
    public static readonly DirectProperty<NavigationSuiteScaffoldState, NavigationSuiteScaffoldValue> TargetValueProperty =
        AvaloniaProperty.RegisterDirect<NavigationSuiteScaffoldState, NavigationSuiteScaffoldValue>(nameof(TargetValue), s => s.TargetValue);

    private readonly Animatable<float> _animation;
    private readonly Foundation.Motion.StateAnimationHost _host = new("Navigation suite state");
    private NavigationSuiteScaffoldValue _current, _target;
    private bool _animating;
    public NavigationSuiteScaffoldValue CurrentValue => _current;
    public NavigationSuiteScaffoldValue TargetValue => _target;
    public new bool IsAnimating => _animating;

    public NavigationSuiteScaffoldState() : this(NavigationSuiteScaffoldValue.Visible) { }
    public NavigationSuiteScaffoldState(NavigationSuiteScaffoldValue initialValue)
    {
        _current = _target = initialValue;
        _animation = new(new FloatConverter(), initialValue == NavigationSuiteScaffoldValue.Visible ? 1f : 0f, VisibilityThresholds.Float);
        _animation.PropertyChanged += (_, _) =>
        {
            SetAndRaise(CurrentValueProperty, ref _current, ValueOf(_animation.Value));
            SetAndRaise(TargetValueProperty, ref _target, ValueOf(_animation.TargetValue));
            SetAndRaise(IsAnimatingProperty, ref _animating, _animation.IsRunning);
        };
    }

    private static NavigationSuiteScaffoldValue ValueOf(float value) =>
        value == 1f ? NavigationSuiteScaffoldValue.Visible : NavigationSuiteScaffoldValue.Hidden;

    /// <summary>Saves the destination even when an animation is still running.</summary>
    public NavigationSuiteScaffoldValue Save() => TargetValue;
    public Task HideAsync(CancellationToken cancellationToken = default) => Animate(0f, cancellationToken);
    public Task ShowAsync(CancellationToken cancellationToken = default) => Animate(1f, cancellationToken);
    public Task ToggleAsync(CancellationToken cancellationToken = default) =>
        TargetValue == NavigationSuiteScaffoldValue.Visible ? HideAsync(cancellationToken) : ShowAsync(cancellationToken);
    public Task SnapToAsync(NavigationSuiteScaffoldValue value, CancellationToken cancellationToken = default)
    {
        Dispatcher.UIThread.VerifyAccess();
        return _animation.SnapToAsync(value == NavigationSuiteScaffoldValue.Visible ? 1f : 0f, cancellationToken);
    }

    private Task Animate(float target, CancellationToken token)
    {
        Dispatcher.UIThread.VerifyAccess();
        token.ThrowIfCancellationRequested();
        var scope = _host.Scope ?? throw new InvalidOperationException("Mount a NavigationSuiteScaffoldLayout before animating its state.");
        return _animation.AnimateToAsync(scope, target, AnimationSpec, cancellationToken: token);
    }

    internal void Attach(Control owner) => _host.Attach(owner);
    internal void Detach(Control owner) => _host.Detach(owner);
}
