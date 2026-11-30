using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Expressive;

public partial class CardPage : UserControl
{
    private bool _showDetails;

    public CardPage()
    {
        InitializeComponent();
    }

    private void ShowItinerary(object? sender, RoutedEventArgs e)
    {
        _showDetails = !_showDetails;
        Summary.Text = _showDetails ? "Friday · Train to Bergen at 14:30" : "Show details";
    }
}
