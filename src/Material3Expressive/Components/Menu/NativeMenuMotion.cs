// Fixed Menu.kt: the outer MutableTransitionState outlives the inner Transition.
// Copyright 2022-2025 The Android Open Source Project. Apache-2.0.
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Rendering;
using MaterialSpring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

/// <summary>One presentation of a native popup. The owner keeps its native
/// open request, dismissal policy, and the decision to reuse or replace a popup.</summary>
internal sealed class NativeMenuMotion : IDisposable
{
    public static readonly AttachedProperty<MaterialSpring?> ScaleAnimationProperty =
        AvaloniaProperty.RegisterAttached<Control, MaterialSpring?>("ScaleAnimation", typeof(NativeMenuMotion));
    public static readonly AttachedProperty<MaterialSpring?> AlphaAnimationProperty =
        AvaloniaProperty.RegisterAttached<Control, MaterialSpring?>("AlphaAnimation", typeof(NativeMenuMotion));
    public static MaterialSpring? GetScaleAnimation(Control owner) => owner.GetValue(ScaleAnimationProperty);
    public static void SetScaleAnimation(Control owner, MaterialSpring? value) => owner.SetValue(ScaleAnimationProperty, value);
    public static MaterialSpring? GetAlphaAnimation(Control owner) => owner.GetValue(AlphaAnimationProperty);
    public static void SetAlphaAnimation(Control owner, MaterialSpring? value) => owner.SetValue(AlphaAnimationProperty, value);

    private readonly Popup _popup;
    private readonly Control _anchor, _layer;
    private readonly Func<bool> _expanded;
    private readonly Action _close;
    private readonly AnimationChildScope _scope;
    private readonly MutableTransitionState<bool> _state = new(false);
    private AnimationChildScope? _appearance;
    private InputElement? _interruptedFocus;
    private IDisposable? _initialOpacity, _hidden, _ignorePointer;
    private bool? _previousHandling;
    private bool _pending;

    internal NativeMenuMotion(Control anchor, Popup popup, Func<bool> expanded, Action close, bool nativePlacement = true)
    {
        _anchor = anchor;
        _popup = popup;
        _layer = popup.Child!;
        _expanded = expanded;
        _close = close;
        _scope = AnimationScope.CreateAttachment(anchor, "Native menu");
        _initialOpacity = _layer.SetValue(Visual.OpacityProperty, 0d, BindingPriority.Animation);
        if (nativePlacement)
        {
            _layer.LayoutUpdated += UpdateOrigin;
            UpdateOrigin(null, EventArgs.Empty);
        }
        _layer.PropertyChanged += LayerChanged;
        SetOpacityParent(null, _layer.GetVisualParent());
        QueueTarget();
    }

    internal void RequestChanged()
    {
        if (_expanded())
        {
            RestoreInput();
            // DefaultMenuInteractionHandler.Open moves selection synchronously,
            // before the next frame can recreate a just-disposed appearance.
            if (_anchor is MenuItem && _hidden is not null)
            {
                _initialOpacity ??= _layer.SetValue(Visual.OpacityProperty, 0d, BindingPriority.Animation);
                _hidden.Dispose();
                _hidden = null;
            }
        }
        else if (_ignorePointer is null)
        {
            // Hit testing alone does not stop a focused or captured command.
            _ignorePointer = _popup.SetValue(InputElement.IsHitTestVisibleProperty, false, BindingPriority.Animation);
            _layer.AddHandler(InputElement.KeyDownEvent, BlockActivation, RoutingStrategies.Tunnel);
            _layer.AddHandler(InputElement.PointerReleasedEvent, BlockActivation, RoutingStrategies.Tunnel);
        }
        QueueTarget();
    }

    private static void BlockActivation(object? sender, RoutedEventArgs e)
    {
        if (e is not KeyEventArgs { Key: Key.Escape or Key.Tab }) e.Handled = true;
    }

    private void RestoreInput()
    {
        if (_ignorePointer is null) return;
        _ignorePointer.Dispose();
        _ignorePointer = null;
        _layer.RemoveHandler(InputElement.KeyDownEvent, BlockActivation);
        _layer.RemoveHandler(InputElement.PointerReleasedEvent, BlockActivation);
    }

    private void QueueTarget()
    {
        if (_pending || _scope.Lifetime.IsCancellationRequested) return;
        _pending = true;
        _ = _scope.Launch(async ct =>
        {
            if (!await _scope.WaitForNextFrameAsync(ct)) return;
            _pending = false;
            UpdateTarget();
        }, "Native menu composition");
    }

    private void UpdateTarget()
    {
        var expanded = _expanded();
        if (!(_state.CurrentState || expanded))
        {
            // Disposing the child completes its former target before the next
            // composition. Do not send the new target to the removed transition.
            var removed = _appearance is not null;
            _state.PropertyChanged -= TransitionChanged;
            _appearance?.Dispose();
            _appearance = null;
            if (TopLevel.GetTopLevel(_layer)?.FocusManager?.GetFocusedElement() is InputElement focused
                && (focused == _layer || _layer.IsVisualAncestorOf(focused)))
                _interruptedFocus = focused;
            _hidden ??= _layer.SetValue(Visual.IsVisibleProperty, false, BindingPriority.Animation);
            _state.TargetState = false;
            if (removed && _state.CurrentState) QueueTarget();
            else _close();
            return;
        }

        _state.TargetState = expanded;
        if (_appearance is null)
        {
            if (GetScaleAnimation(_layer) is null || GetAlphaAnimation(_layer) is null) return;
            _hidden?.Dispose();
            _hidden = null;
            var motion = _appearance = _scope.CreateChild("Native menu appearance");
            var transition = new Transition<bool>(_state, "DropDownMenu");
            var scale = transition.AnimateValue(new FloatConverter(), open => open ? 1f : .8f,
                _ => Spec(GetScaleAnimation(_layer)!.Value));
            var alpha = transition.AnimateValue(new FloatConverter(), open => open ? 1f : 0f,
                _ => Spec(GetAlphaAnimation(_layer)!.Value));
            motion.BindAnimatedValue(_layer, Visual.RenderTransformProperty, scale,
                static value => (ITransform?)new ScaleTransform(value, value));
            motion.BindAnimatedValue(_layer, Visual.OpacityProperty, alpha, static value => (double)Math.Clamp(value, 0, 1));
            _initialOpacity?.Dispose();
            _initialOpacity = null;
            ScaledLayerClip.Bind(motion, _layer);
            _state.PropertyChanged += TransitionChanged;
            _ = motion.Launch(ct => transition.RunAsync(motion, ct), "Native menu appearance");
        }

        // Restore only focus displaced by the temporary removal above.
        if (expanded && _interruptedFocus is { } previous)
        {
            _interruptedFocus = null;
            if ((previous == _layer || _layer.IsVisualAncestorOf(previous))
                && TopLevel.GetTopLevel(_layer)?.FocusManager?.GetFocusedElement() is null)
                previous.Focus();
        }

        static SpringSpec<float> Spec(MaterialSpring spec) => new(spec.DampingRatio, spec.Stiffness, .01f);
    }

    private void TransitionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_state is { CurrentState: false, TargetState: false, IsIdle: true })
            Dispatcher.UIThread.Post(() =>
            {
                if (!_scope.Lifetime.IsCancellationRequested && !_expanded() && _state.IsIdle) _close();
            });
    }

    private void LayerChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == Visual.VisualParentProperty)
            SetOpacityParent(change.OldValue as Visual, change.NewValue as Visual);
        if (change.Property == ScaleAnimationProperty || change.Property == AlphaAnimationProperty)
            QueueTarget();
    }

    // ServerCompositionVisual pushes opacity before the layer's own render options.
    private void SetOpacityParent(Visual? oldParent, Visual? newParent)
    {
        if (oldParent is not null && RenderOptions.GetRequiresFullOpacityHandling(oldParent) == true)
            RenderOptions.SetRequiresFullOpacityHandling(oldParent, _previousHandling);
        if (newParent is not null)
        {
            _previousHandling = RenderOptions.GetRequiresFullOpacityHandling(newParent);
            RenderOptions.SetRequiresFullOpacityHandling(newParent, true);
        }
    }

    private void UpdateOrigin(object? sender, EventArgs e)
    {
        if (!_anchor.IsAttachedToVisualTree()) return;
        var host = _layer.GetVisualAncestors().OfType<Control>().FirstOrDefault(control => control is OverlayPopupHost or PopupRoot);
        if (host is null || host.Bounds.Width <= 0 || host.Bounds.Height <= 0) return;
        static PixelRect Bounds(Control control)
        {
            var a = control.PointToScreen(default);
            var b = control.PointToScreen(new Point(control.Bounds.Width, control.Bounds.Height));
            return new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
        }
        var origin = DropdownMenuPositionProvider.CalculateTransformOrigin(Bounds(_anchor), Bounds(host));
        _layer.RenderTransformOrigin = _layer.FlowDirection == FlowDirection.RightToLeft
            ? new RelativePoint(1 - origin.Point.X, origin.Point.Y, RelativeUnit.Relative) : origin;
    }

    public void Dispose()
    {
        _layer.LayoutUpdated -= UpdateOrigin;
        _layer.PropertyChanged -= LayerChanged;
        _state.PropertyChanged -= TransitionChanged;
        RestoreInput();
        _scope.Dispose();
        _initialOpacity?.Dispose();
        _hidden?.Dispose();
        SetOpacityParent(_layer.GetVisualParent(), null);
    }
}
