using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class SearchBarSandboxContent : UserControl
{
    private static readonly string[] Cities = ["Kyoto", "Lisbon", "Taipei", "Tallinn", "Vienna"];

    public SearchBarSandboxContent()
    {
        InitializeComponent();
        DestinationInput.EditingState.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TextFieldState.Text))
                FilterDestinations();
        };
        FilterDestinations();
    }

    private void FilterDestinations()
    {
        var query = DestinationInput.EditingState.Text;
        var matches = Cities.Where(city => city.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        Destinations.ItemsSource = matches;
        EmptyResults.IsVisible = matches.Length == 0;
    }

    private async void ChooseDestination(object? sender, RoutedEventArgs e)
    {
        if (sender is not ListItem { Content: string city })
            return;

        DestinationInput.EditingState.SetTextAndPlaceCursorAtEnd(city);
        Destination.Text = city;
        await SearchHeader.State!.AnimateToCollapsedAsync().AllowInterruption();
    }

    private async void SubmitQuery(object? sender, RoutedEventArgs e)
    {
        var query = DestinationInput.EditingState.Text;
        Destination.Text = string.IsNullOrWhiteSpace(query) ? "Saved destinations" : $"Search: {query}";
        await SearchHeader.State!.AnimateToCollapsedAsync().AllowInterruption();
    }

    private async void CloseSearch(object? sender, RoutedEventArgs e) =>
        await SearchHeader.State!.AnimateToCollapsedAsync().AllowInterruption();
}
