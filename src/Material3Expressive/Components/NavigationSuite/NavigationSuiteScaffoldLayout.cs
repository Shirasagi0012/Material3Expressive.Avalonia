// NavigationSuiteScaffold.kt / NavigationSuiteScaffoldLayout. Apache-2.0.
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.VisualTree;
using ComposeAnimation;

namespace Material3Expressive.Components;

public enum NavigationSuiteType
{
    ShortNavigationBarCompact, ShortNavigationBarMedium, WideNavigationRailCollapsed, WideNavigationRailExpanded,
    NavigationBar, NavigationRail, NavigationDrawer, None
}

public class NavigationSuiteScaffoldLayout : ContentControl
{
    public static readonly StyledProperty<NavigationSuiteType> NavigationSuiteTypeProperty =
        AvaloniaProperty.Register<NavigationSuiteScaffoldLayout, NavigationSuiteType>(nameof(NavigationSuiteType));
    public static readonly StyledProperty<object?> NavigationSuiteProperty =
        AvaloniaProperty.Register<NavigationSuiteScaffoldLayout, object?>(nameof(NavigationSuite));
    public static readonly StyledProperty<IDataTemplate?> NavigationSuiteTemplateProperty =
        AvaloniaProperty.Register<NavigationSuiteScaffoldLayout, IDataTemplate?>(nameof(NavigationSuiteTemplate));
    public static readonly StyledProperty<object?> PrimaryActionContentProperty =
        AvaloniaProperty.Register<NavigationSuiteScaffoldLayout, object?>(nameof(PrimaryActionContent));
    public static readonly StyledProperty<IDataTemplate?> PrimaryActionContentTemplateProperty =
        AvaloniaProperty.Register<NavigationSuiteScaffoldLayout, IDataTemplate?>(nameof(PrimaryActionContentTemplate));
    public static readonly StyledProperty<HorizontalAlignment> PrimaryActionContentHorizontalAlignmentProperty =
        AvaloniaProperty.Register<NavigationSuiteScaffoldLayout, HorizontalAlignment>(nameof(PrimaryActionContentHorizontalAlignment), HorizontalAlignment.Right);
    public static readonly StyledProperty<INavigationSuiteScaffoldState> StateProperty =
        AvaloniaProperty.Register<NavigationSuiteScaffoldLayout, INavigationSuiteScaffoldState>(nameof(State));

    public NavigationSuiteType NavigationSuiteType { get => GetValue(NavigationSuiteTypeProperty); set => SetValue(NavigationSuiteTypeProperty, value); }
    public object? NavigationSuite { get => GetValue(NavigationSuiteProperty); set => SetValue(NavigationSuiteProperty, value); }
    public IDataTemplate? NavigationSuiteTemplate { get => GetValue(NavigationSuiteTemplateProperty); set => SetValue(NavigationSuiteTemplateProperty, value); }
    public object? PrimaryActionContent { get => GetValue(PrimaryActionContentProperty); set => SetValue(PrimaryActionContentProperty, value); }
    public IDataTemplate? PrimaryActionContentTemplate { get => GetValue(PrimaryActionContentTemplateProperty); set => SetValue(PrimaryActionContentTemplateProperty, value); }
    /// <summary>Logical alignment above a bottom bar. Left means start, Right means end.</summary>
    public HorizontalAlignment PrimaryActionContentHorizontalAlignment { get => GetValue(PrimaryActionContentHorizontalAlignmentProperty); set => SetValue(PrimaryActionContentHorizontalAlignmentProperty, value); }
    private readonly NavigationSuiteScaffoldState _defaultState = new();
    public INavigationSuiteScaffoldState State
    {
        get => GetValue(StateProperty) ?? _defaultState;
        set { ArgumentNullException.ThrowIfNull(value); SetValue(StateProperty, value); }
    }

    private NavigationSuitePanel? _panel;
    private AnimatedState<float>? _progress;
    private INavigationSuiteScaffoldState? _activeState;
    internal float Progress => _progress?.Value ?? (State.CurrentValue == NavigationSuiteScaffoldValue.Visible ? 1f : 0f);

    static NavigationSuiteScaffoldLayout() => TemplateProperty.OverrideDefaultValue<NavigationSuiteScaffoldLayout>(null);


    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _panel = e.NameScope.Find<NavigationSuitePanel>("PART_Layout");
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AttachState();
        // NavigationSuiteScaffoldLayout reads CurrentValue in composition. A
        // synchronous snap still samples the previous placement on this frame.
        _progress = AnimatedState.Create(this, Progress, AnimationCommitPhase.AfterFrame,
            AnimationInterruptionMode.Restart, label: "Navigation suite placement");
        _progress.ValueChanged += _ => _panel?.InvalidateMeasure();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DetachState();
        _progress?.Dispose();
        _progress = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void AttachState()
    {
        if (_activeState is not null || !this.IsAttachedToVisualTree()) return;
        if (State is NavigationSuiteScaffoldState own) own.Attach(this);
        _activeState = State;
        _activeState.PropertyChanged += StateChanged;
    }

    private void DetachState()
    {
        if (_activeState is null) return;
        _activeState.PropertyChanged -= StateChanged;
        if (_activeState is NavigationSuiteScaffoldState own) own.Detach(this);
        _activeState = null;
    }

    private void StateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(INavigationSuiteScaffoldState.CurrentValue))
            UpdateTarget();
    }

    private void UpdateTarget() => _progress?.UpdateTarget(State.CurrentValue == NavigationSuiteScaffoldValue.Visible ? 1f : 0f,
        NavigationSuiteScaffoldState.AnimationSpec);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == StateProperty)
        {
            DetachState();
            AttachState();
            UpdateTarget();
        }
        if (change.Property == NavigationSuiteProperty || change.Property == PrimaryActionContentProperty)
        {
            if (change.OldValue is Control old) LogicalChildren.Remove(old);
            if (change.NewValue is Control current) LogicalChildren.Add(current);
        }
        if (change.Property == NavigationSuiteTypeProperty || change.Property == PrimaryActionContentHorizontalAlignmentProperty)
            _panel?.InvalidateMeasure();
    }
}
