using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class SwipeToDismissPage : UserControl
{
    public SwipeToDismissPage()
    {
        InitializeComponent();
    }

    private void MessageArchived(object? sender, SwipeDismissedEventArgs e)
    {
        ArchiveStatus.Text = "Archived";
        ArchiveButton.IsEnabled = false;
        RestoreButton.IsEnabled = true;
    }

    private async void ArchiveMessage(object? sender, RoutedEventArgs e)
    {
        try
        {
            await Message.State.DismissAsync(SwipeToDismissBoxValue.StartToEnd);
        }
        catch (OperationCanceledException)
        {
            // A new gesture or leaving the page can interrupt the animation.
        }
    }

    private async void RestoreMessage(object? sender, RoutedEventArgs e)
    {
        try
        {
            await Message.State.ResetAsync();
            ArchiveStatus.Text = "In inbox";
            ArchiveButton.IsEnabled = true;
            RestoreButton.IsEnabled = false;
        }
        catch (OperationCanceledException)
        {
            // A newer state operation owns the foreground.
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        GuardedMessage.State = new SwipeToDismissBoxState(SwipeToDismissBoxValue.Settled,
            TopLevel.GetTopLevel(this)!.RenderScaling,
            confirmValueChange: value => value == SwipeToDismissBoxValue.Settled || Pinned.IsChecked != true);
    }

    private async void ReturnPinnedMessage(object? sender, RoutedEventArgs e) =>
        await GuardedMessage.State.SnapToAsync(SwipeToDismissBoxValue.Settled);
}
