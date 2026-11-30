using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class SegmentedButtonPage : UserControl
{
    public SegmentedButtonPage()
    {
        InitializeComponent();
    }

    private void SelectView(object? sender, RoutedEventArgs e)
    {
        foreach (var view in CalendarViews.Items.OfType<SegmentedButton>())
            view.IsSelected = view == sender;
    }

    private void ToggleCalendar(object? sender, RoutedEventArgs e)
    {
        if (sender is SegmentedButton segment)
            segment.IsSelected = !segment.IsSelected;
    }
}
