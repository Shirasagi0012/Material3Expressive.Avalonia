using Avalonia;
using Avalonia.Controls;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Components;

public sealed class SupportingPaneScaffold : ThreePaneScaffold
{
    private static readonly Role[] Order = [Role.Primary, Role.Secondary, Role.Tertiary];
    protected override IReadOnlyList<Role> PaneOrder => Order;
    protected override ThreePaneAdaptStrategies DefaultStrategies => ThreePaneAdaptStrategies.Supporting;

    public static readonly StyledProperty<Control?> MainPaneProperty =
        AvaloniaProperty.Register<SupportingPaneScaffold, Control?>(nameof(MainPane));
    public Control? MainPane { get => GetValue(MainPaneProperty); set => SetValue(MainPaneProperty, value); }
    public static readonly StyledProperty<Control?> SupportingPaneProperty =
        AvaloniaProperty.Register<SupportingPaneScaffold, Control?>(nameof(SupportingPane));
    public Control? SupportingPane { get => GetValue(SupportingPaneProperty); set => SetValue(SupportingPaneProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MainPaneProperty) SetPane(Role.Primary, MainPane);
        if (change.Property == SupportingPaneProperty) SetPane(Role.Secondary, SupportingPane);
    }
}
