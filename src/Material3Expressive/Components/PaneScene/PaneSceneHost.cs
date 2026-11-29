// Fixed ThreePaneScaffoldScene.kt. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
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

    public PaneSceneHost()
    {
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
            if (scaffold is not null) scaffold.PaneExpansionDragHandle = null;
            _presenter.Child = null;
            Array.Clear(_panes);
            scaffold = null;
        }
        if (scene is null) return;

        var listDetail = scene.Strategy.Layout == PaneSceneLayout.ListDetail;
        scaffold ??= listDetail ? new ListDetailPaneScaffold() : new SupportingPaneScaffold();
        scaffold.Directive = scene.Strategy.Directive;
        scaffold.Value = scene.ScaffoldValue;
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
            pane ??= new AnimatedPane { Child = new SceneContent() };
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
    }

    private sealed class SceneContent : Decorator
    {
        private object? _key;
        private Func<Control>? _create;
        private bool _attached;

        public void SetEntry(PaneSceneEntry? entry, Func<Control>? create)
        {
            if (Equals(_key, entry?.ContentKey) && _create == create) return;
            _key = entry?.ContentKey;
            _create = create;
            if (_attached) Child = _create?.Invoke();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _attached = true;
            Child = _create?.Invoke();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _attached = false;
            Child = null;
            base.OnDetachedFromVisualTree(e);
        }
    }
}
