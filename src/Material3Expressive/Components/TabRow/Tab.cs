using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

/// <summary>A Compose-style controlled Tab. Click and Command never mutate IsSelected.</summary>
public class Tab : Avalonia.Controls.Button
{
    public static readonly AttachedProperty<MaterialInteractionSource?> InteractionSourceProperty = TabAppearance.InteractionSourceProperty;
    /// <summary>Optional shared input/feedback stream. External interactions never select the tab.</summary>
    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }
    public static readonly StyledProperty<bool> IsSelectedProperty = AvaloniaProperty.Register<Tab, bool>(nameof(IsSelected));
    public static readonly StyledProperty<object?> IconProperty = AvaloniaProperty.Register<Tab, object?>(nameof(Icon));
    public static readonly StyledProperty<IDataTemplate?> IconTemplateProperty = AvaloniaProperty.Register<Tab, IDataTemplate?>(nameof(IconTemplate));
    public static readonly AttachedProperty<TabContentLayout> ContentLayoutProperty = TabAppearance.ContentLayoutProperty;
    public static readonly AttachedProperty<Color?> SelectedContentColorProperty = TabAppearance.SelectedContentColorProperty;
    public static readonly AttachedProperty<Color?> UnselectedContentColorProperty = TabAppearance.UnselectedContentColorProperty;
    public bool IsSelected { get => GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }
    public object? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public IDataTemplate? IconTemplate { get => GetValue(IconTemplateProperty); set => SetValue(IconTemplateProperty, value); }
    public TabContentLayout ContentLayout { get => GetValue(ContentLayoutProperty); set => SetValue(ContentLayoutProperty, value); }
    public Color? SelectedContentColor { get => GetValue(SelectedContentColorProperty); set => SetValue(SelectedContentColorProperty, value); }
    public Color? UnselectedContentColor { get => GetValue(UnselectedContentColorProperty); set => SetValue(UnselectedContentColorProperty, value); }
    private SelectableKeyActivation _activation;

    public Tab() => LostFocus += (_, _) => _activation.Cancel();
    protected override Type StyleKeyOverride => typeof(Tab);
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsSelectedProperty)
        {
            PseudoClasses.Set(":selected", IsSelected);
            (ControlAutomationPeer.CreatePeerForElement(this) as TabAutomationPeer)?.RaisePropertyChangedEvent(
                SelectionItemPatternIdentifiers.IsSelectedProperty, change.OldValue, change.NewValue);
        }
        if (change.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled) _activation.Cancel();
    }

    protected override void OnKeyDown(KeyEventArgs e) => _activation.KeyDown(this, e, base.OnKeyDown);
    protected override void OnKeyUp(KeyEventArgs e) => _activation.KeyUp(this, e, base.OnKeyUp, OnClick);
    protected override void OnClick()
    {
        if (!_activation.SuppressClick) base.OnClick();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new TabAutomationPeer(this);
    private sealed class TabAutomationPeer(Tab owner) : ButtonAutomationPeer(owner), ISelectionItemProvider
    {
        public bool IsSelected => owner.IsSelected;
        public ISelectionProvider? SelectionContainer => owner.FindAncestorOfType<TabRow>() is { } row ? ControlAutomationPeer.CreatePeerForElement(row) as ISelectionProvider : null;
        public void Select() => Invoke();
        public void AddToSelection() => Invoke();
        public void RemoveFromSelection() { }
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.TabItem;
        protected override string GetClassNameCore() => nameof(Tab);
    }
}
