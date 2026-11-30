using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Expressive;

public partial class PullToRefreshPage : UserControl
{
    public PullToRefreshPage()
    {
        InitializeComponent();
    }

    private void RequestRefresh(object? sender, EventArgs e) => BeginRefresh();
    private void StartRefresh(object? sender, RoutedEventArgs e) => BeginRefresh();

    private void BeginRefresh()
    {
        Inbox.IsRefreshing = true;
        LastSync.Text = "Syncing inbox";
    }

    private void CompleteRefresh(object? sender, RoutedEventArgs e)
    {
        Inbox.IsRefreshing = false;
        LastSync.Text = $"Last synced at {DateTime.Now:T}";
    }
}
