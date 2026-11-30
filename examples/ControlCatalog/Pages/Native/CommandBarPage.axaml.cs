using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Native;

public partial class CommandBarPage : UserControl
{
    public CommandBarPage()
    {
        InitializeComponent();
    }

    private void ShowAllDetails(object? sender, RoutedEventArgs e)
    {
        ShowPlatform.IsChecked = true;
        ShowTime.IsChecked = true;
    }
}
