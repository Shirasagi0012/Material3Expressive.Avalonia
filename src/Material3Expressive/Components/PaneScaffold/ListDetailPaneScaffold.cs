using Avalonia;
using Avalonia.Controls;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Components;

public sealed class ListDetailPaneScaffold : ThreePaneScaffold
{
    private static readonly Role[] Order = [Role.Secondary, Role.Primary, Role.Tertiary];
    protected override IReadOnlyList<Role> PaneOrder => Order;
    protected override ThreePaneAdaptStrategies DefaultStrategies => ThreePaneAdaptStrategies.ListDetail;

    public static readonly StyledProperty<Control?> DetailPaneProperty =
        AvaloniaProperty.Register<ListDetailPaneScaffold, Control?>(nameof(DetailPane));
    public Control? DetailPane { get => GetValue(DetailPaneProperty); set => SetValue(DetailPaneProperty, value); }
    public static readonly StyledProperty<Control?> ListPaneProperty =
        AvaloniaProperty.Register<ListDetailPaneScaffold, Control?>(nameof(ListPane));
    public Control? ListPane { get => GetValue(ListPaneProperty); set => SetValue(ListPaneProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DetailPaneProperty) SetPane(Role.Primary, DetailPane);
        if (change.Property == ListPaneProperty) SetPane(Role.Secondary, ListPane);
    }
}
