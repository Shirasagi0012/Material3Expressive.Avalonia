using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class NavigationRailSandboxContent : UserControl
{
    public NavigationRailSandboxContent()
    {
        InitializeComponent();
    }

    private async void OpenRail(object? sender, RoutedEventArgs e) => await Rail.State.ExpandAsync().AllowInterruption();

    private async void CloseRail(object? sender, RoutedEventArgs e) => await Rail.State.CollapseAsync().AllowInterruption();

    private async void SelectDestination(object? sender, RoutedEventArgs e)
    {
        if (sender is not WideNavigationRailItem selected)
            return;

        foreach (var item in Rail.Items.OfType<WideNavigationRailItem>())
            item.IsSelected = item == selected;

        Destination.Text = selected.Label?.ToString();
        await Rail.State.CollapseAsync().AllowInterruption();
    }
}
