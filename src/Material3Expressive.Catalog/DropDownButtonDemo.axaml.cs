using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Material3Expressive.Catalog;

public partial class DropDownButtonDemo : Window
{
    public DropDownButtonDemo()
    {
        InitializeComponent();
    }

    private void OnPick(object? sender, RoutedEventArgs e) =>
        PickedText.Text = (sender as MenuItem)?.Header?.ToString() ?? "(none)";
}
