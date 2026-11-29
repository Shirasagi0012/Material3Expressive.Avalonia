// LevitatedPaneScrim.kt at the fixed AndroidX baseline. Apache-2.0.
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Material3Expressive.Components;

/// <summary>Full-size clickable background for a levitated pane.</summary>
public sealed class LevitatedPaneScrim : Button
{
    public static readonly StyledProperty<Action?> DismissActionProperty =
        AvaloniaProperty.Register<LevitatedPaneScrim, Action?>(nameof(DismissAction));
    public Action? DismissAction { get => GetValue(DismissActionProperty); set => SetValue(DismissActionProperty, value); }

    static LevitatedPaneScrim()
    {
        BackgroundProperty.OverrideDefaultValue<LevitatedPaneScrim>(new ImmutableSolidColorBrush(Color.FromArgb(82, 0, 0, 0)));
        HorizontalAlignmentProperty.OverrideDefaultValue<LevitatedPaneScrim>(Avalonia.Layout.HorizontalAlignment.Stretch);
        VerticalAlignmentProperty.OverrideDefaultValue<LevitatedPaneScrim>(Avalonia.Layout.VerticalAlignment.Stretch);
    }

    public LevitatedPaneScrim()
    {
        FocusAdorner = null;
        Template = new FuncControlTemplate<LevitatedPaneScrim>((owner, _) =>
            new Border { [!Border.BackgroundProperty] = owner[!BackgroundProperty] });
    }

    protected override void OnClick()
    {
        base.OnClick();
        DismissAction?.Invoke();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ScrimPeer(this);
    private sealed class ScrimPeer(LevitatedPaneScrim owner) : ControlAutomationPeer(owner), IInvokeProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Custom;
        protected override bool IsControlElementCore() => owner.DismissAction is null;
        protected override bool IsContentElementCore() => owner.DismissAction is null;
        protected override object? GetProviderCore(Type type) => type == typeof(IInvokeProvider)
            ? owner.DismissAction is null ? this : null : base.GetProviderCore(type);
        public void Invoke() { if (owner.IsEffectivelyEnabled && owner.DismissAction is null) owner.OnClick(); }
    }
}
