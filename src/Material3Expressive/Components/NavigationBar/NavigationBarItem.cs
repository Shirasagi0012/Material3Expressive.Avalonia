using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

/// <summary>A bottom navigation destination. Click/Command requests navigation; IsSelected is externally owned.</summary>
public class NavigationBarItem : Button
{
    /// <summary>An optional shared input and feedback stream; selection remains application-owned.</summary>
    public static readonly StyledProperty<MaterialInteractionSource?> InteractionSourceProperty =
        AvaloniaProperty.Register<NavigationBarItem, MaterialInteractionSource?>(nameof(InteractionSource));
    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }
    private IndicationSourceBinding _indicationSource;

    public static readonly StyledProperty<object?> IconProperty =
        AvaloniaProperty.Register<NavigationBarItem, object?>(nameof(Icon), null);
    public object? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }

    public static readonly StyledProperty<IDataTemplate?> IconTemplateProperty =
        AvaloniaProperty.Register<NavigationBarItem, IDataTemplate?>(nameof(IconTemplate), null);
    public IDataTemplate? IconTemplate { get => GetValue(IconTemplateProperty); set => SetValue(IconTemplateProperty, value); }

    public static readonly StyledProperty<object?> LabelProperty =
        AvaloniaProperty.Register<NavigationBarItem, object?>(nameof(Label), null);
    public object? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

    public static readonly StyledProperty<IDataTemplate?> LabelTemplateProperty =
        AvaloniaProperty.Register<NavigationBarItem, IDataTemplate?>(nameof(LabelTemplate), null);
    public IDataTemplate? LabelTemplate { get => GetValue(LabelTemplateProperty); set => SetValue(LabelTemplateProperty, value); }

    public static readonly StyledProperty<bool> IsSelectedProperty =
        AvaloniaProperty.Register<NavigationBarItem, bool>(nameof(IsSelected), false);
    public bool IsSelected { get => GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }

    public static readonly StyledProperty<bool> AlwaysShowLabelProperty =
        AvaloniaProperty.Register<NavigationBarItem, bool>(nameof(AlwaysShowLabel), true);
    public bool AlwaysShowLabel { get => GetValue(AlwaysShowLabelProperty); set => SetValue(AlwaysShowLabelProperty, value); }

    public static readonly StyledProperty<Color> SelectedIconColorProperty =
        AvaloniaProperty.Register<NavigationBarItem, Color>(nameof(SelectedIconColor), default);
    public Color SelectedIconColor { get => GetValue(SelectedIconColorProperty); set => SetValue(SelectedIconColorProperty, value); }

    public static readonly StyledProperty<Color> SelectedTextColorProperty =
        AvaloniaProperty.Register<NavigationBarItem, Color>(nameof(SelectedTextColor), default);
    public Color SelectedTextColor { get => GetValue(SelectedTextColorProperty); set => SetValue(SelectedTextColorProperty, value); }

    public static readonly StyledProperty<Color> IndicatorColorProperty =
        AvaloniaProperty.Register<NavigationBarItem, Color>(nameof(IndicatorColor), default);
    public Color IndicatorColor { get => GetValue(IndicatorColorProperty); set => SetValue(IndicatorColorProperty, value); }

    public static readonly StyledProperty<Color> UnselectedIconColorProperty =
        AvaloniaProperty.Register<NavigationBarItem, Color>(nameof(UnselectedIconColor), default);
    public Color UnselectedIconColor { get => GetValue(UnselectedIconColorProperty); set => SetValue(UnselectedIconColorProperty, value); }

    public static readonly StyledProperty<Color> UnselectedTextColorProperty =
        AvaloniaProperty.Register<NavigationBarItem, Color>(nameof(UnselectedTextColor), default);
    public Color UnselectedTextColor { get => GetValue(UnselectedTextColorProperty); set => SetValue(UnselectedTextColorProperty, value); }

    public static readonly StyledProperty<Color> DisabledIconColorProperty =
        AvaloniaProperty.Register<NavigationBarItem, Color>(nameof(DisabledIconColor), default);
    public Color DisabledIconColor { get => GetValue(DisabledIconColorProperty); set => SetValue(DisabledIconColorProperty, value); }

    public static readonly StyledProperty<Color> DisabledTextColorProperty =
        AvaloniaProperty.Register<NavigationBarItem, Color>(nameof(DisabledTextColor), default);
    public Color DisabledTextColor { get => GetValue(DisabledTextColorProperty); set => SetValue(DisabledTextColorProperty, value); }

    private readonly NavigationItemPresenters<NavigationBarItemLayout> _presenters;
    private NavigationBarItemAutomationPeer? _peer;
    private SelectableKeyActivation _activation;

    public NavigationBarItem()
    {
        _presenters = new(this, () => (IsSelected, IconTarget, TextTarget), UpdateIconSemantics);
        // NavigationBar.kt maps using the measured item width and the token width.
        // The vertical offset stays 12 DIP even with a hidden label or a tall item.
        MaterialInteraction.GetOrCreate(this).PressPositionMapper = origin =>
        {
            var scale = Avalonia.Layout.LayoutHelper.GetLayoutScale(this);
            if (_presenters.Layout is not { } layout) return origin;
            var indicatorWidth = Foundation.MathUtils.DipToPx((float)layout.IndicatorWidth, (float)scale);
            var itemWidth = Foundation.MathUtils.DipToPx((float)Bounds.Width, (float)scale);
            return new Point(origin.X - (itemWidth - indicatorWidth) / (2 * scale), origin.Y - 12);
        };
        LostFocus += (_, _) => _activation.Cancel();
    }

    protected override Type StyleKeyOverride => typeof(NavigationBarItem);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        _presenters.ReleaseMotion();
        base.OnApplyTemplate(e);
        _presenters.ApplyTemplate(e.NameScope, IndicatorColor);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _indicationSource.ConnectIfAttached(this, InteractionSourceProperty);
        _presenters.Attach();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _indicationSource.Disconnect(this);
        _presenters.ReleaseMotion();
        _activation.Cancel();
        _presenters.DisconnectLayout();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == InteractionSourceProperty)
            _indicationSource.ConnectIfAttached(this, InteractionSourceProperty);
        if (change.Property == IsSelectedProperty)
        {
            PseudoClasses.Set(":selected", IsSelected);
            if (_peer is { } peer)
                peer.RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, change.OldValue, change.NewValue);
        }
        if (change.Property == IsSelectedProperty || change.Property == IsEffectivelyEnabledProperty
            || change.Property == SelectedIconColorProperty || change.Property == SelectedTextColorProperty
            || change.Property == UnselectedIconColorProperty || change.Property == UnselectedTextColorProperty
            || change.Property == DisabledIconColorProperty || change.Property == DisabledTextColorProperty)
            _presenters.UpdateTargets();
        if (change.Property == IsSelectedProperty || change.Property == AlwaysShowLabelProperty || change.Property == LabelProperty)
            UpdateIconSemantics();
        if (change.Property == IndicatorColorProperty)
            _presenters.SetIndicatorColor(IndicatorColor);
    }

    private Color IconTarget => !IsEffectivelyEnabled ? DisabledIconColor : IsSelected ? SelectedIconColor : UnselectedIconColor;
    private Color TextTarget => !IsEffectivelyEnabled ? DisabledTextColor : IsSelected ? SelectedTextColor : UnselectedTextColor;

    private void UpdateIconSemantics() => _peer?.RefreshChildren();

    protected override AutomationPeer OnCreateAutomationPeer() => _peer = new NavigationBarItemAutomationPeer(this);

    protected override void OnKeyDown(KeyEventArgs e) => _activation.KeyDown(this, e, base.OnKeyDown);
    protected override void OnKeyUp(KeyEventArgs e) => _activation.KeyUp(this, e, base.OnKeyUp, OnClick);
    protected override void OnClick()
    {
        if (!_activation.SuppressClick) base.OnClick();
    }

    private sealed class NavigationBarItemAutomationPeer(NavigationBarItem owner) : ButtonAutomationPeer(owner), ISelectionItemProvider
    {
        public void RefreshChildren() => InvalidateChildren();
        public bool IsSelected => owner.IsSelected;
        public ISelectionProvider? SelectionContainer => owner.FindAncestorOfType<NavigationBar>() is { } rail ? ControlAutomationPeer.CreatePeerForElement(rail) as ISelectionProvider : null;
        public void Select() => Invoke();
        public void AddToSelection() => Invoke();
        // Upstream selectable exposes a click action, not an independent deselection action.
        public void RemoveFromSelection() { }
        protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() =>
            owner._presenters.GetAutomationChildren(owner.Label is not null, owner.AlwaysShowLabel, owner.IsSelected);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.TabItem;
        protected override string GetClassNameCore() => nameof(NavigationBarItem);
        protected override string? GetNameCore() =>
            !string.IsNullOrEmpty(AutomationProperties.GetName(owner)) ? base.GetNameCore()
            : owner.Label is not null && (owner.AlwaysShowLabel || owner.IsSelected)
                ? owner.Label as string ?? base.GetNameCore() : base.GetNameCore();
    }
}

