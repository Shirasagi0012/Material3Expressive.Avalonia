using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class ExposedDropdownMenuPage : UserControl
{
    public ExposedDropdownMenuPage()
    {
        InitializeComponent();
    }

    private void ChangeExpansion(object? sender, ExpandedChangeRequestedEventArgs e)
    {
        if (sender is ExposedDropdownMenuBox menu)
            menu.IsExpanded = e.Expanded;
    }

    private void ChooseDelivery(object? sender, RoutedEventArgs e)
    {
        if (sender is DropdownMenuItem item)
            Delivery.Text = item.Content?.ToString();
        DeliveryMenu.IsExpanded = false;
    }

    private void ChooseCity(object? sender, RoutedEventArgs e)
    {
        if (sender is DropdownMenuItem item)
            City.Text = item.Content?.ToString();
        CityMenu.IsExpanded = false;
    }
}
