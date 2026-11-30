using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Native;

public partial class PrimitivesPage : UserControl
{
    private int _refreshCount;

    public PrimitivesPage()
    {
        InitializeComponent();
    }

    private void OnRefreshClick(object? sender, RoutedEventArgs e) => DeparturesRefresh.RequestRefresh();

    private async void OnRefreshRequested(object? sender, RefreshRequestedEventArgs e)
    {
        var deferral = e.GetDeferral();
        RefreshButton.IsEnabled = false;
        RefreshCountText.Text = "Refreshing…";
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
            RefreshCountText.Text = ++_refreshCount == 1 ? "Updated 1 time" : $"Updated {_refreshCount} times";
        }
        finally
        {
            deferral.Complete();
            RefreshButton.IsEnabled = true;
        }
    }

    public static IReadOnlyList<Departure> Departures { get; } =
    [
        new("Riverside", "2"),
        new("Hillcrest", "4"),
        new("Oak Park", "1")
    ];
}

public sealed record Departure(string Destination, string Platform);
