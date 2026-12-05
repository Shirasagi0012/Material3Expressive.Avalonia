using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class ExposedDropdownMenuPage : UserControl
{
    private static readonly string[] Cities = ["Kyoto", "Oslo", "Seoul", "Taichung", "Tainan", "Taipei", "Tokyo"];
    private bool _allowCityExpansion;

    public ExposedDropdownMenuPage()
    {
        InitializeComponent();
        CitySuggestions.ItemsSource = Cities;
    }

    private void ChangeExpansion(object? sender, ExpandedChangeRequestedEventArgs e)
    {
        if (sender is ExposedDropdownMenuBox menu)
            menu.IsExpanded = e.Expanded;
    }

    private void ChooseDelivery(object? sender, RoutedEventArgs e)
    {
        if (sender is DropdownMenuItem item)
            Delivery.Text = item.Content?.ToString();
        DeliveryMenu.IsExpanded = false;
    }

    private void ChangeCityExpansion(object? sender, ExpandedChangeRequestedEventArgs e)
    {
        _allowCityExpansion = e.Expanded;
        CityMenu.IsExpanded = _allowCityExpansion && CitySuggestions.Items.Count > 0;
    }

    private void FilterCities(object? sender, TextChangedEventArgs e)
    {
        var query = City.Text ?? "";
        var matches = Cities.Where(MatchesQuery).ToArray();
        CitySuggestions.ItemsSource = matches;
        CityMenu.IsExpanded = _allowCityExpansion && matches.Length > 0;
        MaterialTextField.SetSupportingText(City, matches.Length == 0 ? "No matching destinations" : null);

        bool MatchesQuery(string city)
        {
            var start = 0;
            foreach (var letter in query)
            {
                var index = city.IndexOf(letter.ToString(), start, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                    return false;
                start = index + 1;
            }
            return true;
        }
    }

    private void ChooseCity(object? sender, RoutedEventArgs e)
    {
        if (sender is not DropdownMenuItem { Content: string city })
            return;

        _allowCityExpansion = false;
        CityMenu.IsExpanded = false;
        City.Text = city;
        City.ClearSelection();
        City.CaretIndex = city.Length;
    }
}
