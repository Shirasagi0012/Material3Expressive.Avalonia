using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Expressive;

public partial class BadgePage : UserControl
{
    private int _count = 98;

    public BadgePage()
    {
        InitializeComponent();
    }

    private void AddNotification(object? sender, RoutedEventArgs e) => SetCount(_count + 1);
    private void ClearNotifications(object? sender, RoutedEventArgs e) => SetCount(0);

    private void SetCount(int count)
    {
        _count = count;
        Counter.Content = count > 99 ? "99+" : count.ToString();
        Counter.IsVisible = count > 0;
        AutomationProperties.SetName(Counter, count == 1 ? "1 notification" : $"{count} notifications");
    }
}
