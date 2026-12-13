// Fixed ThreePaneScaffoldScene.kt. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using ComposeAnimation;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Components;

/// <summary>Displays the current list–detail or supporting pane scene from an application-owned back stack.</summary>
public sealed partial class PaneSceneHost : Control
{
    public static readonly StyledProperty<ThreePaneScaffoldScene?> SceneProperty =
        AvaloniaProperty.Register<PaneSceneHost, ThreePaneScaffoldScene?>(nameof(Scene));
    public static readonly StyledProperty<PaneExpansionState?> PaneExpansionStateProperty =
        ThreePaneScaffold.PaneExpansionStateProperty.AddOwner<PaneSceneHost>();
    public static readonly StyledProperty<Control?> PaneExpansionDragHandleProperty =
        ThreePaneScaffold.PaneExpansionDragHandleProperty.AddOwner<PaneSceneHost>();

    public ThreePaneScaffoldScene? Scene { get => GetValue(SceneProperty); set => SetValue(SceneProperty, value); }
    public PaneExpansionState? PaneExpansionState { get => GetValue(PaneExpansionStateProperty); set => SetValue(PaneExpansionStateProperty, value); }
    public Control? PaneExpansionDragHandle { get => GetValue(PaneExpansionDragHandleProperty); set => SetValue(PaneExpansionDragHandleProperty, value); }

    private readonly Decorator _presenter = new();
    private readonly AnimatedPane?[] _panes = new AnimatedPane?[3];
    internal ThreePaneScaffold? Scaffold => _presenter.Child as ThreePaneScaffold;
    private IDisposable? _scheduledTarget;

    public static readonly DirectProperty<PaneSceneHost, MutableThreePaneScaffoldState?> ScaffoldStateProperty =
        AvaloniaProperty.RegisterDirect<PaneSceneHost, MutableThreePaneScaffoldState?>(nameof(ScaffoldState), h => h.ScaffoldState);
    private MutableThreePaneScaffoldState? _state;
    public MutableThreePaneScaffoldState? ScaffoldState
    {
        get => _state;
        private set => SetAndRaise(ScaffoldStateProperty, ref _state, value);
    }

    private static readonly AttachedProperty<PaneSceneHost?> SceneHostProperty =
        AvaloniaProperty.RegisterAttached<PaneSceneHost, Control, PaneSceneHost?>("SceneHost", inherits: true);
    public static PaneSceneHost? GetSceneHost(Control content) => content.GetValue(SceneHostProperty);

    public PaneSceneHost()
    {
        _presenter.SetValue(SceneHostProperty, this);
        LogicalChildren.Add(_presenter);
        VisualChildren.Add(_presenter);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _presenter.Measure(availableSize);
        return _presenter.DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _presenter.Arrange(new Rect(finalSize));
        return finalSize;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == SceneProperty) Present(e.GetOldValue<ThreePaneScaffoldScene?>());
        if (_trackingBack && ((e.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled) ||
            (e.Property == IsVisibleProperty && !IsEffectivelyVisible))) TryCancelBackProgress();
        if (Scaffold is not { } scaffold) return;
        if (e.Property == PaneExpansionStateProperty) scaffold.PaneExpansionState = PaneExpansionState;
        if (e.Property == PaneExpansionDragHandleProperty) scaffold.PaneExpansionDragHandle = PaneExpansionDragHandle;
    }

    private void Present(ThreePaneScaffoldScene? previous)
    {
        var scene = Scene;
        var scaffold = Scaffold;
        if (scene is null || previous?.Strategy.Layout != scene.Strategy.Layout || !Equals(previous.Key, scene.Key))
        {
            CancelScheduledTarget();
            _trackingBack = false;
            if (scaffold is not null) scaffold.PaneExpansionDragHandle = null;
            _presenter.Child = null;
            Array.Clear(_panes);
            scaffold = null;
            ScaffoldState = scene is null ? null : new(scene.ScaffoldValue);
        }
        if (scene is null) return;

        var listDetail = scene.Strategy.Layout == PaneSceneLayout.ListDetail;
        scaffold ??= listDetail ? new ListDetailPaneScaffold() : new SupportingPaneScaffold();
        scaffold.Directive = scene.Strategy.Directive;
        scaffold.ScaffoldState = ScaffoldState;
        scaffold.PaneExpansionState = PaneExpansionState;
        scaffold.PaneExpansionDragHandle = PaneExpansionDragHandle;
        var list = listDetail ? scene.GetEntry(Role.Secondary) : null;
        foreach (var role in Enum.GetValues<Role>())
        {
            var entry = scene.GetEntry(role);
            var detail = listDetail && role == Role.Primary;
            ref var pane = ref _panes[(int)role];
            if (entry is null && !detail)
            {
                pane = null;
                continue;
            }
            pane ??= new AnimatedPane { Child = new SceneContent(role) };
            var content = (SceneContent)pane.Child!;
            content.SetEntry(entry, entry?.CreateContent ?? scene.DetailPlaceholder);
            ThreePaneScaffold.SetPreferredWidth(pane, entry?.PreferredWidth ?? double.NaN);
            ThreePaneScaffold.SetPreferredHeight(pane, entry?.PreferredHeight ?? double.NaN);
            ThreePaneScaffold.SetPreferredWidthProportion(pane, entry?.PreferredWidthProportion ?? double.NaN);
            ThreePaneScaffold.SetPreferredHeightProportion(pane, entry?.PreferredHeightProportion ?? double.NaN);
            pane.EnterTransition = entry?.EnterTransition;
            pane.ExitTransition = entry?.ExitTransition;
            // In the fixed list-detail scene, the detail's bounds spec comes from the list entry.
            var boundsSpec = (detail ? list : entry)?.BoundsAnimationSpec;
            if (boundsSpec is null) pane.ClearValue(AnimatedPane.BoundsAnimationSpecProperty);
            else pane.BoundsAnimationSpec = boundsSpec;
        }
        if (scaffold is ListDetailPaneScaffold mail)
        {
            mail.ListPane = _panes[(int)Role.Secondary];
            mail.DetailPane = _panes[(int)Role.Primary];
        }
        else if (scaffold is SupportingPaneScaffold supporting)
        {
            supporting.MainPane = _panes[(int)Role.Primary];
            supporting.SupportingPane = _panes[(int)Role.Secondary];
        }
        scaffold.ExtraPane = _panes[(int)Role.Tertiary];
        _presenter.Child = scaffold;
        if (_trackingBack && previous is not null && previous.Entries.SequenceEqual(scene.Entries) &&
            previous.ScaffoldValue == scene.ScaffoldValue && previous.PreviousScaffoldValue == scene.PreviousScaffoldValue) return;
        var resume = _trackingBack;
        _trackingBack = false;
        ScheduleSceneTarget(resume);
    }

    private void CancelScheduledTarget()
    {
        _scheduledTarget?.Dispose();
        _scheduledTarget = null;
    }

    private void ScheduleSceneTarget(bool resume)
    {
        CancelScheduledTarget();
        if (Scene is not { } scene || ScaffoldState is not { } state || (!resume && state.TargetState == scene.ScaffoldValue)) return;
        if (!this.IsAttachedToVisualTree()) { _ = state.SnapToAsync(scene.ScaffoldValue); return; }
        _scheduledTarget = AnimationScope.Get(this).ScheduleFrameCommit(() =>
        {
            _scheduledTarget = null;
            _ = state.AnimateToAsync(scene.ScaffoldValue);
        });
    }

    private sealed class SceneContent(Role role) : Decorator
    {
        private object? _key;
        private Func<Control>? _create;
        private IDisposable? _pending;

        public void SetEntry(PaneSceneEntry? entry, Func<Control>? create)
        {
            if (Equals(_key, entry?.ContentKey) && _create == create) return;
            _key = entry?.ContentKey;
            _create = create;
            if (_pending is null && this.IsAttachedToVisualTree()) Child = _create?.Invoke();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            // ThreePaneScaffoldScene.kt changes the target in LaunchedEffect.
            // The new, previously hidden entry composes on the following frame.
            // Keep the pane itself measured so its slide duration is available.
            if (GetSceneHost(this)?.ScaffoldState is { ProgressFraction: 0 } state &&
                state.CurrentState[role] == PaneAdaptedValue.Hidden && state.TargetState[role] != PaneAdaptedValue.Hidden)
                _pending = AnimationScope.Get(this).ScheduleFrameCommit(Present);
            else Present();
        }

        private void Present()
        {
            _pending = null;
            Child = _create?.Invoke();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _pending?.Dispose();
            _pending = null;
            Child = null;
            base.OnDetachedFromVisualTree(e);
        }
    }
}
