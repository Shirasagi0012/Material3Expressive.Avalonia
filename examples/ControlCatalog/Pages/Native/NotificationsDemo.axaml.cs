using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Native;

public partial class NotificationsDemo : UserControl
{
    public NotificationsDemo() => InitializeComponent();

    private void ShowTimed(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow window)
            window.Notifications.Show(new Notification("Map downloaded", "Cedar Loop is ready for offline use.",
                NotificationType.Success, TimeSpan.FromSeconds(3)));
    }

    private void ShowPersistent(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow window)
            window.Notifications.Show(new Notification("Trail closure", "The east footbridge is closed.",
                NotificationType.Warning, TimeSpan.Zero));
    }

    private void DismissAll(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow window)
            window.Notifications.CloseAll();
    }
}
