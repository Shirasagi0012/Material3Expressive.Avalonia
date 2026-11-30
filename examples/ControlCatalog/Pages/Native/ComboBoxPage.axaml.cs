using Avalonia.Controls;

namespace ControlCatalog.Pages.Native;

public partial class ComboBoxPage : UserControl
{
    public ComboBoxPage()
    {
        InitializeComponent();
    }

    private void OnDeliveryChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not ComboBox delivery)
            return;

        DataValidationErrors.SetErrors(delivery, delivery.SelectedItem is ComboBoxItem { Content: "Express" }
            ? ["Express delivery is unavailable for this order. Choose Standard or Pickup."]
            : null);
    }
}
