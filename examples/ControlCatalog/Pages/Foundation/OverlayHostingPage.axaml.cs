using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Foundation.Overlays;

namespace ControlCatalog.Pages.Foundation;

public partial class OverlayHostingPage : UserControl
{
    public OverlayHostingPage() => InitializeComponent();

    private void OnOpenEditor(object? sender, RoutedEventArgs e)
    {
        FolderName.Text = CurrentFolder.Text;
        FolderDialog.IsOpen = true;
    }

    private void OnSaveName(object? sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(FolderName.Text))
        {
            CurrentFolder.Text = FolderName.Text.Trim();
            FolderDialog.IsOpen = false;
        }
    }

    private void OnCancelEditor(object? sender, RoutedEventArgs e) => FolderDialog.IsOpen = false;

    private void OnDismissEditor(object? sender, DismissRequestedEventArgs e) => FolderDialog.IsOpen = false;

    private void OnOpenReview(object? sender, RoutedEventArgs e) => ReviewDialog.IsOpen = true;

    private void OnCloseReview(object? sender, RoutedEventArgs e) => ReviewDialog.IsOpen = false;

    private void OnDismissReview(object? sender, DismissRequestedEventArgs e) => ReviewDialog.IsOpen = false;
}
