/* SwipeToDismissBox.kt and desktop Draggable.kt: gestures and dismissal effects.
 * Copyright 2023-2026 The Android Open Source Project; Apache-2.0. */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Foundation.Input;

namespace Material3Expressive.Components;

public sealed class SwipeDismissedEventArgs(SwipeToDismissBoxValue direction) : RoutedEventArgs(SwipeToDismissBox.DismissedEvent)
{
    public SwipeToDismissBoxValue Direction { get; } = direction;
}

/// <summary>A foreground content slot that slides horizontally over a stationary background.</summary>
public class SwipeToDismissBox : ContentControl
{
    public static readonly StyledProperty<SwipeToDismissBoxState> StateProperty = AvaloniaProperty.Register<SwipeToDismissBox, SwipeToDismissBoxState>(nameof(State));
    public static readonly StyledProperty<object?> BackgroundContentProperty = AvaloniaProperty.Register<SwipeToDismissBox, object?>(nameof(BackgroundContent));
    public static readonly StyledProperty<IDataTemplate?> BackgroundContentTemplateProperty = AvaloniaProperty.Register<SwipeToDismissBox, IDataTemplate?>(nameof(BackgroundContentTemplate));
    public static readonly StyledProperty<bool> EnableDismissFromStartToEndProperty = AvaloniaProperty.Register<SwipeToDismissBox, bool>(nameof(EnableDismissFromStartToEnd), true);
    public static readonly StyledProperty<bool> EnableDismissFromEndToStartProperty = AvaloniaProperty.Register<SwipeToDismissBox, bool>(nameof(EnableDismissFromEndToStart), true);
    public static readonly StyledProperty<bool> GesturesEnabledProperty = AvaloniaProperty.Register<SwipeToDismissBox, bool>(nameof(GesturesEnabled), true);
    public static readonly RoutedEvent<SwipeDismissedEventArgs> DismissedEvent = RoutedEvent.Register<SwipeToDismissBox, SwipeDismissedEventArgs>(nameof(Dismissed), RoutingStrategies.Bubble);

    public SwipeToDismissBoxState State { get => GetValue(StateProperty); set => SetValue(StateProperty, value ?? throw new ArgumentNullException(nameof(value))); }
    public object? BackgroundContent { get => GetValue(BackgroundContentProperty); set => SetValue(BackgroundContentProperty, value); }
    public IDataTemplate? BackgroundContentTemplate { get => GetValue(BackgroundContentTemplateProperty); set => SetValue(BackgroundContentTemplateProperty, value); }
    public bool EnableDismissFromStartToEnd { get => GetValue(EnableDismissFromStartToEndProperty); set => SetValue(EnableDismissFromStartToEndProperty, value); }
    public bool EnableDismissFromEndToStart { get => GetValue(EnableDismissFromEndToStartProperty); set => SetValue(EnableDismissFromEndToStartProperty, value); }
    public bool GesturesEnabled { get => GetValue(GesturesEnabledProperty); set => SetValue(GesturesEnabledProperty, value); }
    public event EventHandler<SwipeDismissedEventArgs>? Dismissed { add => AddHandler(DismissedEvent, value); remove => RemoveHandler(DismissedEvent, value); }

    private SwipeToDismissBoxState? _attachedState;
    private SwipeToDismissBoxLayout? _layout;
    private readonly RowDrag _drag;
    private int _dismissGeneration;
    private AnimationChildScope? _effects;

    private sealed class RowDrag(SwipeToDismissBox owner) : HorizontalDrag(owner)
    {
        protected override bool Enabled => owner.GesturesEnabled && owner._attachedState is
            { SettledValue: SwipeToDismissBoxValue.Settled } state && float.IsFinite(state.OffsetPx);
        protected override bool GrabImmediately(Visual source) => owner.State.IsAnimationRunning;

        // Ordinary row buttons share a press with swipe-to-dismiss. The buttons in a slider's
        // track, editor or scrollbar own a continuous gesture even when later moves bubble.
        protected override bool SharesPress(Visual source)
        {
            var button = source.GetSelfAndVisualAncestors().TakeWhile(v => v != owner).OfType<Button>().FirstOrDefault();
            return button is not null && !button.GetVisualAncestors().TakeWhile(v => v != owner)
                .Any(v => v is Track or RangeBase or TextBox);
        }

        protected override void Begin() => owner._attachedState!.BeginDrag(this, owner);
        protected override void DragBy(float deltaPx) => owner._attachedState!.DragBy(deltaPx);
        protected override void End(float velocityPx, bool detached)
        {
            if (detached) owner._attachedState!.CancelDrag();
            else _ = owner._attachedState!.EndDrag(velocityPx);
        }
    }

    public SwipeToDismissBox()
    {
        _drag = new RowDrag(this);
        SetCurrentValue(StateProperty, new SwipeToDismissBoxState());
    }
    protected override bool RegisterContentPresenter(ContentPresenter presenter) =>
        presenter.Name == "PART_BackgroundPresenter" || base.RegisterContentPresenter(presenter);
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_layout is not null) _layout.Owner = null;
        _drag.Cancel();
        base.OnApplyTemplate(e);
        _layout = e.NameScope.Find<SwipeToDismissBoxLayout>("PART_Layout");
        if (_layout is not null) _layout.Owner = this;
        AttachState();
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); AttachState(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _drag.Cancel();
        _dismissGeneration++;
        _effects?.Dispose();
        _effects = null;
        if (_attachedState is { } state) { state.PropertyChanged -= StateChanged; state.Detach(this); }
        _attachedState = null;
        base.OnDetachedFromVisualTree(e);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BackgroundContentProperty)
        {
            if (change.OldValue is ILogical oldChild) LogicalChildren.Remove(oldChild);
            if (change.NewValue is ILogical newChild) LogicalChildren.Add(newChild);
        }
        if (change.Property == StateProperty) { _drag.Cancel(); AttachState(); }
        if (change.Property == GesturesEnabledProperty) _drag.ConfigurationChanged(_effects);
        if (change.Property == IsEffectivelyEnabledProperty || change.Property == FlowDirectionProperty)
            _drag.Cancel();
        if (change.Property == EnableDismissFromStartToEndProperty || change.Property == EnableDismissFromEndToStartProperty)
            _layout?.InvalidateArrange();
    }
    private void AttachState()
    {
        if (!this.IsAttachedToVisualTree() || _attachedState == State) return;
        _dismissGeneration++;
        if (_attachedState is { } old) { old.PropertyChanged -= StateChanged; old.Detach(this); }
        _effects?.Dispose();
        _effects = AnimationScope.CreateAttachment(this, "Swipe to dismiss effects");
        _attachedState = State;
        State.Attach(this);
        State.PropertyChanged += StateChanged;
        _layout?.InvalidateArrange();
        ScheduleDismissed(initial: true);
    }
    private void StateChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == SwipeToDismissBoxState.CurrentOffsetProperty) _layout?.InvalidateArrange();
        if (e.Property == SwipeToDismissBoxState.SettledValueProperty) ScheduleDismissed();
    }
    private void ScheduleDismissed(bool initial = false)
    {
        var generation = ++_dismissGeneration;
        var state = State;
        if (state.SettledValue == SwipeToDismissBoxValue.Settled) return;
        // Initial LaunchedEffect runs before the first anchors are measured. In particular,
        // an initially dismissed, unmeasured state reports DismissDirection == Settled.
        if (initial) { RaiseEvent(new SwipeDismissedEventArgs(state.DismissDirection)); return; }
        void Notify()
        {
            if (generation == _dismissGeneration && this.IsAttachedToVisualTree() && State == state)
                RaiseEvent(new SwipeDismissedEventArgs(state.DismissDirection));
        }
        if (state.IsSettlingAnimation)
        {
            // Animation writes precede recomposition in the same frame.
            Dispatcher.UIThread.Post(Notify);
            return;
        }
        var scope = _effects!;
        _ = scope.Launch(async ct =>
        {
            // LaunchedEffect(settledValue) observes the committed state on recomposition.
            if (!await scope.WaitForNextFrameAsync(ct)) return;
            Notify();
        }, "Swipe dismissal callback");
    }
}
