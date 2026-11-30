using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Expressive;

public partial class SplitButtonPage : UserControl
{
    public SplitButtonPage()
    {
        InitializeComponent();
    }

    private void Save(object? sender, RoutedEventArgs e) => SaveStatus.Text = "Draft saved";
    private void SaveCopy(object? sender, RoutedEventArgs e) => SaveStatus.Text = "Copy saved";
    private void ShowPreview(object? sender, RoutedEventArgs e) => Preview.IsVisible = !Preview.IsVisible;
}
