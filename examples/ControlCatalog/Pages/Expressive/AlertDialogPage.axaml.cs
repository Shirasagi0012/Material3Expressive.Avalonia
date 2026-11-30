using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Foundation.Overlays;

namespace ControlCatalog.Pages.Expressive;

public partial class AlertDialogPage : UserControl
{
    public AlertDialogPage()
    {
        InitializeComponent();
    }

    private void OpenConfirmation(object? sender, RoutedEventArgs e) => Confirmation.IsOpen = true;

    private void Archive(object? sender, RoutedEventArgs e)
    {
        Outcome.Text = "Notebook archived";
        ArchiveButton.IsEnabled = false;
        Confirmation.IsOpen = false;
    }

    private void Restore(object? sender, RoutedEventArgs e)
    {
        Outcome.Text = "Notebook in library";
        ArchiveButton.IsEnabled = true;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Confirmation.IsOpen = false;
    private void DismissConfirmation(object? sender, DismissRequestedEventArgs e) => Confirmation.IsOpen = false;

    private void OpenRename(object? sender, RoutedEventArgs e)
    {
        DraftName.Text = NotebookName.Text;
        RenameDialog.IsOpen = true;
    }

    private void Rename(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(DraftName.Text))
        {
            DraftName.Focus();
            return;
        }

        NotebookName.Text = DraftName.Text.Trim();
        RenameDialog.IsOpen = false;
    }

    private void DismissRename(object? sender, DismissRequestedEventArgs e) => RenameDialog.IsOpen = false;
}
