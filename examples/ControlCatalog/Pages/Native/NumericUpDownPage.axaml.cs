using Avalonia.Controls;

namespace ControlCatalog.Pages.Native;

public partial class NumericUpDownPage : UserControl
{
    public NumericUpDownPage()
    {
        InitializeComponent();
    }

    private static readonly string[] ShippingSpeeds = ["Standard", "Express", "Overnight"];

    private void ChangeShippingSpeed(object? sender, SpinEventArgs e)
    {
        if (sender is not ButtonSpinner spinner)
            return;

        var current = Array.IndexOf(ShippingSpeeds, spinner.Content as string);
        var step = e.Direction == SpinDirection.Increase ? 1 : -1;
        spinner.Content = ShippingSpeeds[(current + step + ShippingSpeeds.Length) % ShippingSpeeds.Length];
    }
}
