/*
 * Portions translated from AndroidX Label.kt, Copyright 2023 The Android Open Source Project.
 * Licensed under the Apache License, Version 2.0 (http://www.apache.org/licenses/LICENSE-2.0).
 * Fixed baseline: docs/upstream-baseline.json; Label / HandleInteractions / LabelStateImpl.
 */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Overlays;
using ComposeAnimation;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

/// <summary>Appends a label above its content while the shared interaction source is active.</summary>
/// <remarks>
/// Corresponds to Material3 Label, not Avalonia's text Label. Only press, drag and hover events
/// control visibility. The content must use the same interaction source; this wrapper does not
/// synthesize input. Persistent labels are always visible. Labels do not animate or arbitrate with
/// other tooltips, and do not take keyboard focus. Interaction-driven visibility and changes
/// to the active source are committed together on the next composition frame.
/// </remarks>
public class TooltipLabel : ContentControl
{
    public static readonly StyledProperty<object?> LabelProperty =
        AvaloniaProperty.Register<TooltipLabel, object?>(nameof(Label));
    public static readonly StyledProperty<IDataTemplate?> LabelTemplateProperty =
        AvaloniaProperty.Register<TooltipLabel, IDataTemplate?>(nameof(LabelTemplate));
    public static readonly StyledProperty<MaterialInteractionSource?> InteractionSourceProperty =
        AvaloniaProperty.Register<TooltipLabel, MaterialInteractionSource?>(nameof(InteractionSource));
    public static readonly StyledProperty<bool> IsPersistentProperty =
        AvaloniaProperty.Register<TooltipLabel, bool>(nameof(IsPersistent));

    public object? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public IDataTemplate? LabelTemplate { get => GetValue(LabelTemplateProperty); set => SetValue(LabelTemplateProperty, value); }
    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }
    public bool IsPersistent { get => GetValue(IsPersistentProperty); set => SetValue(IsPersistentProperty, value); }

    private readonly TooltipPresenter _presenter = new();
    private readonly TooltipPopup _popup;
    private readonly List<MaterialInteractionEvent> _activeInteractions = [];
    private MaterialInteractionSource? _source;
    private Grid? _root;
    private TopLevel? _topLevel;
    private bool _wasVisible, _targetVisible, _visible, _persistent;
    private bool _deferVisibility;
    private IDisposable? _presentation;

    internal bool IsPresented => _popup.IsOpen;

    public TooltipLabel()
    {
        _popup = new TooltipPopup(this, _presenter, _presenter);
        LogicalChildren.Add(_popup);
        _presenter.Bind(ContentPresenter.ContentProperty, this.GetObservable(LabelProperty));
        _presenter.Bind(ContentPresenter.ContentTemplateProperty, this.GetObservable(LabelTemplateProperty));
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        _popup.Close();
        _root?.Children.Remove(_popup);
        base.OnApplyTemplate(e);
        _root = e.NameScope.Find<Grid>("PART_Root");
        _root?.Children.Add(_popup);
        UpdatePresentation();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        _topLevel?.AddHandler(PointerPressedEvent, OnOutsidePressed, RoutingStrategies.Tunnel, true);
        AnimationScope.AddScopeChangedHandler(this, ScopeChanged);
        CommitPresentation();
        // A Window being mounted establishes its overlay layer in the first layout pass.
        Dispatcher.UIThread.Post(() =>
        {
            if (this.IsAttachedToVisualTree()) { ApplyTemplate(); UpdatePresentation(); }
        });
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _topLevel?.RemoveHandler(PointerPressedEvent, OnOutsidePressed);
        AnimationScope.RemoveScopeChangedHandler(this, ScopeChanged);
        _presentation?.Dispose();
        _presentation = null;
        DetachSource();
        _visible = _persistent = false;
        _topLevel = null;
        _popup.Close();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LabelProperty)
        {
            if (change.OldValue is ILogical old) LogicalChildren.Remove(old);
            if (change.NewValue is ILogical child) LogicalChildren.Add(child);
        }
        if ((change.Property == InteractionSourceProperty || change.Property == IsPersistentProperty)
            && this.IsAttachedToVisualTree())
            SchedulePresentation();
        if (change.Property == FlowDirectionProperty)
            _popup.UpdatePosition(force: true);
    }

    // Label.kt changes BasicTooltipState immediately. BasicTooltipBox reads
    // state.isVisible during composition, so a new popup cannot receive the
    // outside press which followed a hover in the very same input frame.
    private void SchedulePresentation()
    {
        if (_topLevel is null || _presentation is not null) return;
        _presentation = AnimationScope.Get(this).ScheduleFrameCommit(CommitPresentation);
    }

    private void ScopeChanged(object? sender, AnimationScopeChangedEventArgs e)
    {
        if (_presentation is null || e.NewScope is not { } scope) return;
        _presentation.Dispose();
        _presentation = scope.ScheduleFrameCommit(CommitPresentation);
    }

    private void CommitPresentation()
    {
        _presentation = null;
        var source = IsPersistent ? null : InteractionSource;
        if (_persistent != IsPersistent || _source != source)
        {
            DetachSource();
            _persistent = _targetVisible = IsPersistent;
            _source = source;
            if (source is not null) source.Interaction += OnInteraction;
        }
        if (_deferVisibility)
        {
            // End events from disposal happen after this frame read isVisible.
            _deferVisibility = false;
            SchedulePresentation();
            return;
        }
        _visible = _targetVisible;
        UpdatePresentation();
    }

    private void DetachSource()
    {
        if (_source is not null) _source.Interaction -= OnInteraction;
        _source = null;
        _activeInteractions.Clear();
        _wasVisible = _targetVisible = _deferVisibility = false;
    }

    private void OnInteraction(MaterialInteractionEvent interaction)
    {
        // Label.kt HandleInteractions: ending events remove their exact start object. React only
        // when the aggregate changes, so hover exit during an ongoing drag cannot hide the label.
        switch (interaction)
        {
            case MaterialInteractionEvent.Press or MaterialInteractionEvent.DragStart or MaterialInteractionEvent.HoverEnter:
                _activeInteractions.Add(interaction); break;
            case MaterialInteractionEvent.Release release: _activeInteractions.Remove(release.Start); break;
            case MaterialInteractionEvent.CancelPress cancel: _activeInteractions.Remove(cancel.Start); break;
            case MaterialInteractionEvent.DragStop stop: _activeInteractions.Remove(stop.Start); break;
            case MaterialInteractionEvent.DragCancel cancel: _activeInteractions.Remove(cancel.Start); break;
            case MaterialInteractionEvent.HoverExit exit: _activeInteractions.Remove(exit.Start); break;
        }
        var visible = _activeInteractions.Count != 0;
        if (visible == _wasVisible) return;
        _wasVisible = _targetVisible = visible;
        _deferVisibility = interaction.FromComposition;
        SchedulePresentation();
    }

    private void UpdatePresentation()
    {
        if (_root is null || _topLevel is null) return;
        if (_visible)
        {
            if (_popup.IsOpen || !OverlayMount.DeferNestedOpen(this, UpdatePresentation)) _popup.ShowFor(_topLevel);
        }
        else _popup.Close();
    }

    private void OnOutsidePressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_popup.IsOpen || _persistent || _presenter.Bounds.Contains(e.GetPosition(_presenter))) return;
        // BasicTooltipState.dismiss does not change the interaction collector's wasVisible flag.
        // Another start while the aggregate remains active must not reopen the dismissed popup.
        _targetVisible = _deferVisibility = false;
        SchedulePresentation();
    }
}
