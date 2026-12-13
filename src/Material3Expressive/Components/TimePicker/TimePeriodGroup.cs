using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace Material3Expressive.Components;

internal sealed class TimePeriodGroup : StackPanel
{
    // PeriodToggle uses absolute place(), even in RTL. Only the placement is
    // physical. Descendant labels still receive LocalLayoutDirection.
    protected override bool BypassFlowDirectionPolicies => true;

    protected override AutomationPeer OnCreateAutomationPeer() => new TimePeriodGroupPeer(this);
}

// TimePicker.kt PeriodToggleImpl makes both layouts a named selectable group.
internal sealed class TimePeriodGroupPeer(Panel owner) : ControlAutomationPeer(owner), ISelectionProvider
{
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
    protected override string GetNameCore() => base.GetNameCore() is { Length: > 0 } name
        ? name : DateTimeStrings.Get("TimePickerPeriodToggle");

    public bool CanSelectMultiple => false;
    public bool IsSelectionRequired => owner.Children.OfType<TimePeriodButton>().Any();
    public IReadOnlyList<AutomationPeer> GetSelection() => owner.Children.OfType<TimePeriodButton>()
        .Where(button => button.IsChecked == true).Select(CreatePeerForElement).OfType<AutomationPeer>().ToArray();
}
