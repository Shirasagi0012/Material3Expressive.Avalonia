/*
 * Portions translated from AndroidX Switch.kt, Copyright 2022 The Android Open Source Project.
 * Licensed under the Apache License, Version 2.0 (http://www.apache.org/licenses/LICENSE-2.0).
 * Fixed baseline: docs/upstream-baseline.json; ThumbNode.
 */
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

// Also PART_SwitchKnob: native ToggleSwitch owns Canvas.Left and drag activation.
internal sealed class SwitchThumbLayout : Panel
{
    public static readonly StyledProperty<Foundation.Motion.SpringSpec?> ThumbAnimationProperty =
        AvaloniaProperty.Register<SwitchThumbLayout, Foundation.Motion.SpringSpec?>(nameof(ThumbAnimation));
    public Foundation.Motion.SpringSpec? ThumbAnimation { get => GetValue(ThumbAnimationProperty); set => SetValue(ThumbAnimationProperty, value); }
    public static readonly StyledProperty<double> StateLayerSizeProperty =
        AvaloniaProperty.Register<SwitchThumbLayout, double>(nameof(StateLayerSize));
    public double StateLayerSize { get => GetValue(StateLayerSizeProperty); set => SetValue(StateLayerSizeProperty, value); }

    private SwitchTrack Track => (SwitchTrack)this.GetVisualParent()!;
    private bool _dimensionsChanged;
    private Control? _owner;
    private bool Checked => _owner is ToggleSwitch toggle ? toggle.IsChecked == true : (_owner as SwitchDisplay)?.IsChecked == true;
    private MaterialInteractionController? _interaction;
    private readonly MaterialInteractionSource _localSource = new();
    private MaterialInteractionSource? _thumbSource;
    private int _pressCount;
    private bool _sourcePressed;
    private AnimationChildScope? _attachScope;
    private Animatable<float>? _sizeAnim, _offsetAnim;
    private float _initialSize = float.NaN, _initialOffset = float.NaN;
    private float _sizePx, _offsetPx;
    private bool _updatePending;
    private bool _checked;
    private bool _nativeDragging, _dragging, _dragHandoff;
    private float _dragSizePx, _dragOffsetPx;
    internal double PaintedSize { get; private set; }
    internal double PaintedOffset { get; private set; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attachScope = AnimationScope.Get(this).CreateChild("Switch thumb");
        // A reparent rebuilds the owned scope on the next frame and ends this child.
        // The replacement scope arrives through ScopeChanged while the thumb stays attached.
        AnimationScope.AddScopeChangedHandler(this, ScopeRebuilt);
        _owner = (Control)TemplatedParent!;
        _checked = Checked;
        _interaction = MaterialInteraction.GetOrCreate(_owner);
        _interaction.IsRippleBounded = false;
        _interaction.RippleRadius = StateLayerSize / 2;
        _interaction.RippleFollowsPresenterCenter = true;
        _thumbSource = _owner.GetValue(SwitchAppearance.InteractionSourceProperty) ?? _localSource;
        _thumbSource.Interaction += ReceiveThumbInteraction;
        _interaction.ConnectSource(_thumbSource);
        // Observe the existing controller after its tunnel handlers, without another input
        // state machine or an activation path.
        _owner.PropertyChanged += OwnerChanged;
        if (_owner is SwitchDisplay)
        {
            this.GetVisualDescendants().OfType<MaterialSurface>().Single().ConnectInteraction(_owner);
            return;
        }
        _owner.AddHandler(InputElement.PointerPressedEvent, InputChanged, RoutingStrategies.Tunnel, true);
        _owner.AddHandler(InputElement.PointerReleasedEvent, InputChanged, RoutingStrategies.Tunnel, true);
        _owner.AddHandler(InputElement.PointerMovedEvent, InputChanged, RoutingStrategies.Tunnel, true);
        _owner.AddHandler(InputElement.KeyDownEvent, InputChanged, RoutingStrategies.Tunnel, true);
        _owner.AddHandler(InputElement.KeyUpEvent, InputChanged, RoutingStrategies.Tunnel, true);
        _owner.PointerCaptureLost += CaptureLost;
        _owner.LostFocus += InputChanged;
        _owner.Classes.CollectionChanged += ClassesChanged;
        if (Children.FirstOrDefault() is { } moving) moving.PropertyChanged += MovingChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _interaction?.ConnectSource(null);
        if (_thumbSource is not null) _thumbSource.Interaction -= ReceiveThumbInteraction;
        _thumbSource = null;
        _pressCount = 0;
        _sourcePressed = false;
        AnimationScope.RemoveScopeChangedHandler(this, ScopeRebuilt);
        if (_owner is { } owner)
        {
            owner.RemoveHandler(InputElement.PointerPressedEvent, InputChanged);
            owner.RemoveHandler(InputElement.PointerReleasedEvent, InputChanged);
            owner.RemoveHandler(InputElement.PointerMovedEvent, InputChanged);
            owner.RemoveHandler(InputElement.KeyDownEvent, InputChanged);
            owner.RemoveHandler(InputElement.KeyUpEvent, InputChanged);
            owner.PointerCaptureLost -= CaptureLost;
            owner.LostFocus -= InputChanged;
            owner.PropertyChanged -= OwnerChanged;
            owner.Classes.CollectionChanged -= ClassesChanged;
        }
        if (Children.FirstOrDefault() is { } moving) moving.PropertyChanged -= MovingChanged;
        _attachScope?.Dispose(); _attachScope = null;
        _sizeAnim = _offsetAnim = null;
        _initialSize = _initialOffset = float.NaN;
        _updatePending = false;
        _nativeDragging = _dragging = _dragHandoff = false;
        _owner = null; _interaction = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void ScopeRebuilt(object? sender, AnimationScopeChangedEventArgs e)
    {
        if (e.NewScope is not { } scope || !this.IsAttachedToVisualTree()) return;
        _attachScope?.Dispose();
        _updatePending = false;
        var motion = _attachScope = scope.CreateChild("Switch thumb");
        if (_sizeAnim is { } size) motion.SubscribeValue(size, value => { _sizePx = value; InvalidateMeasure(); });
        if (_offsetAnim is { } offset) motion.SubscribeValue(offset, value => { _offsetPx = value; InvalidateMeasure(); });
        ScheduleThumbUpdate();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ThumbAnimationProperty) InvalidateMeasure();
        if (change.Property == StateLayerSizeProperty && _interaction is not null)
            _interaction.RippleRadius = StateLayerSize / 2;
    }

    internal void InvalidateDimensions()
    {
        _dimensionsChanged = true;
        InvalidateMeasure();
    }

    private void InputChanged(object? sender, RoutedEventArgs e) => InvalidateMeasure();
    private void ClassesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        var dragging = _owner?.Classes.Contains(":dragging") == true;
        if (dragging != _nativeDragging)
        {
            _nativeDragging = dragging;
            if (dragging) ReadDragPosition();
            else EndDrag();
        }
        InvalidateMeasure();
    }
    private void MovingChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != Canvas.LeftProperty) return;
        if (_nativeDragging && _interaction?.Interaction.HasFlag(InteractionState.Pressed) == true)
            ReadDragPosition();
        InvalidateMeasure();
    }
    private void ReadDragPosition()
    {
        var left = Canvas.GetLeft(Children[0]);
        // ToggleSwitch clears Canvas.Left before removing :dragging and writing IsChecked.
        // Keep the last finite position until that native release sequence has finished.
        if (!double.IsFinite(left)) return;
        if (!_dragging) _offsetAnim?.Stop();
        _dragging = true;
        _dragOffsetPx = (float)((Track.TrackOutlineWidth + Math.Clamp(left, 0, Track.KnobSize.Width)) * LayoutHelper.GetLayoutScale(this));
    }
    private void CaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        EndDrag();
        InvalidateMeasure();
    }
    private void EndDrag()
    {
        if (!_dragging) return;
        _dragging = false;
        _dragHandoff = true;
        _dragSizePx = (float)(PaintedSize * LayoutHelper.GetLayoutScale(this));
        ScheduleThumbUpdate();
    }
    private void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == SwitchAppearance.InteractionSourceProperty && _owner is { } owner)
        {
            // Fixed ThumbNode collects only in onAttach: changing its source field does not
            // restart that collector. The indication node does move to the replacement source.
            _interaction!.ConnectSource(owner.GetValue(SwitchAppearance.InteractionSourceProperty) ?? _localSource);
            _interaction.ResetSourceIndication();
            // ThumbElement.update also calls ThumbNode.update even when checked is unchanged;
            // it initializes the lazy size/offset Animatables from their first measurement.
            ScheduleThumbUpdate();
        }
        if (e.Property == InputElement.IsEffectivelyEnabledProperty)
        {
            if (_owner?.IsEffectivelyEnabled == false) EndDrag();
            InvalidateMeasure();
        }
        if (e.Property == SwitchAppearance.ThumbIconProperty || e.Property == SwitchAppearance.ThumbIconTemplateProperty)
            InvalidateMeasure();
        if (e.Property != Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty && e.Property != SwitchDisplay.IsCheckedProperty) return;
        ScheduleThumbUpdate();
    }
    private void ReceiveThumbInteraction(MaterialInteractionEvent interaction)
    {
        // ThumbNode counts events, including unmatched ends; it does not maintain identities.
        switch (interaction)
        {
            case MaterialInteractionEvent.Press: _pressCount++; break;
            case MaterialInteractionEvent.Release or MaterialInteractionEvent.CancelPress: _pressCount--; break;
        }
        var pressed = _pressCount > 0;
        if (_sourcePressed == pressed) return;
        _sourcePressed = pressed;
        InvalidateMeasure();
    }
    private void ScheduleThumbUpdate()
    {
        if (!this.IsAttachedToVisualTree() || _updatePending || _attachScope is not { } motion
            || motion.Lifetime.IsCancellationRequested) return;
        _updatePending = true;
        // ThumbElement.update runs during recomposition. Ordinary state changes initialize
        // from the first measurement; native drag release instead hands off the current pose.
        _ = motion.Launch(async ct =>
        {
            if (!await motion.WaitForNextFrameAsync(ct)) return;
            _updatePending = false;
            _checked = Checked;
            if (!float.IsNaN(_initialSize) && _sizeAnim is null)
            {
                _sizeAnim = new Animatable<float>(new FloatConverter(), _dragHandoff ? _dragSizePx : _initialSize, VisibilityThresholds.Float);
                _offsetAnim = new Animatable<float>(new FloatConverter(), _dragHandoff ? _dragOffsetPx : _initialOffset, VisibilityThresholds.Float);
                motion.SubscribeValue(_sizeAnim, value => { _sizePx = value; InvalidateMeasure(); });
                motion.SubscribeValue(_offsetAnim, value => { _offsetPx = value; InvalidateMeasure(); });
            }
            if (_dragHandoff && _sizeAnim is { } size && _offsetAnim is { } offset)
            {
                // A drag owns the visible position, not the old animation's value or velocity.
                // Resume both tracks together from the displayed pose after native writeback.
                await Task.WhenAll(size.SnapToAsync(_dragSizePx, ct), offset.SnapToAsync(_dragOffsetPx, ct));
                _dragHandoff = false;
                if (!_dragging && _owner is ToggleSwitch owner)
                    Canvas.SetLeft(Children[0], owner.IsChecked == true ? Track.KnobSize.Width : 0);
            }
            InvalidateMeasure();
        }, "Switch thumb update");
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var track = Track;
        if (Children.Count == 0 || _owner is null) return track.KnobSize;
        var scale = (float)LayoutHelper.GetLayoutScale(this);
        var content = this.GetVisualDescendants().OfType<ContentPresenter>().First();
        content.Measure(Size.Infinity);
        var hasContent = content.DesiredSize.Width != 0 && content.DesiredSize.Height != 0;
        var pressed = _sourcePressed;
        var size = (float)(pressed ? track.PressedHandleWidth : hasContent || _checked ? track.SelectedHandleWidth : track.UnselectedHandleWidth) * scale;
        var minBound = ((float)track.TrackSize.Height * scale - size) / 2;
        var maxBound = (float)track.ThumbPathLength * scale;
        var outline = (float)track.TrackOutlineWidth * scale;
        var offset = pressed ? _checked ? maxBound - outline : outline
            : _checked ? maxBound : minBound;
        if (_dimensionsChanged)
        {
            // A layout density change replaces the coordinate system of both animatables.
            _dimensionsChanged = false;
            _initialSize = size;
            _initialOffset = offset;
            if (_dragging) ReadDragPosition();
            // ToggleSwitch only refreshes Canvas.Left when its own Bounds or value changes.
            // A fixed outer size can hide a change to the knob panel's drag range.
            else if (!_dragHandoff && _owner is ToggleSwitch { IsChecked: true })
                Canvas.SetLeft(Children[0], track.KnobSize.Width);
            if (_sizeAnim is not null) _ = _sizeAnim.SnapToAsync(size);
            if (_offsetAnim is not null) _ = _offsetAnim.SnapToAsync(offset);
        }
        else if (float.IsNaN(_initialSize) && float.IsNaN(_initialOffset))
        {
            _initialSize = size; _initialOffset = offset;
        }
        var measuredSize = (int)(_sizeAnim is null ? size : _sizePx) / (double)scale;
        _interaction?.InitializeRippleDrawGeometry(new Size(measuredSize, measuredSize));
        if (!_dragHandoff) Animate(_sizeAnim, size);
        if (!_dragging && !_dragHandoff) Animate(_offsetAnim, offset);
        void Animate(Animatable<float>? track, float target)
        {
            if (track is null || track.TargetValue == target || !this.IsAttachedToVisualTree()
                || _attachScope is not { } motion || motion.Lifetime.IsCancellationRequested) return;
            if (!pressed && ThumbAnimation is null) return;
            IFiniteAnimationSpec<float> animationSpec = pressed ? new SnapSpec<float>()
                : new SpringSpec<float>(ThumbAnimation!.Value.DampingRatio, ThumbAnimation.Value.Stiffness, 0.01f);
            // ThumbNode launches animateTo directly; interruption retains current velocity.
            _ = motion.Launch(ct => track.AnimateToAsync(motion, target, animationSpec, cancellationToken: ct), "Switch thumb animation");
        }
        PaintedSize = (int)(_dragHandoff ? _dragSizePx : _sizeAnim is null ? size : _sizePx) / (double)scale;
        PaintedOffset = (int)(_offsetAnim is null ? offset : _offsetPx) / (double)scale;
        if (_dragging || _dragHandoff) PaintedOffset = _dragOffsetPx / scale;
        Children[0].Measure(new Size(PaintedSize, PaintedSize));
        return track.KnobSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count != 0)
        {
            var scale = LayoutHelper.GetLayoutScale(this);
            var top = MathUtils.RoundToInt((Track.TrackSize.Height - PaintedSize) * scale / 2) / scale;
            Children[0].Arrange(new Rect(PaintedOffset, top, PaintedSize, PaintedSize));
        }
        return finalSize;
    }
}
