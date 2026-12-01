using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Native;

public partial class ContentPageDemo : UserControl
{
    public ContentPageDemo()
    {
        InitializeComponent();
    }

    private void SwapStops(object? sender, RoutedEventArgs e)
    {
        (Stop.Text, Platform.Text) = Stop.Text == "Riverside"
            ? ("West End", "Platform 4")
            : ("Riverside", "Platform 2");
    }
}
