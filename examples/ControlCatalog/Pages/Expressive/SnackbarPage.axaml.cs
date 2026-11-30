using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class SnackbarPage : UserControl
{
    private CancellationTokenSource? _pageLifetime;
    private int _revision;

    public SnackbarPage()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _pageLifetime = new CancellationTokenSource();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _pageLifetime?.Cancel();
        _pageLifetime?.Dispose();
        _pageLifetime = null;
        base.OnDetachedFromVisualTree(e);
    }

    private async void SaveDraft(object? sender, RoutedEventArgs e)
    {
        if (_pageLifetime is null)
            return;

        try
        {
            await Messages.State.ShowSnackbarAsync($"Draft saved · Revision {++_revision}",
                cancellationToken: _pageLifetime.Token);
        }
        catch (OperationCanceledException)
        {
            // Leaving the page cancels pending messages, including queued saves.
        }
    }

    private async void ArchiveNotebook(object? sender, RoutedEventArgs e)
    {
        if (_pageLifetime is null)
            return;

        Folder.Text = "Notebook in archive";
        ArchiveButton.IsEnabled = false;
        try
        {
            var result = await UndoMessages.State.ShowSnackbarAsync("Notebook archived", actionLabel: "Undo",
                withDismissAction: true, cancellationToken: _pageLifetime.Token);
            if (result == SnackbarResult.ActionPerformed)
            {
                Folder.Text = "Notebook in library";
                ArchiveButton.IsEnabled = true;
            }
        }
        catch (OperationCanceledException)
        {
            // The page no longer owns the action.
        }
    }
}
