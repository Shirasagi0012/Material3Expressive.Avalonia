using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class ChipPage : UserControl
{
    public ChipPage()
    {
        InitializeComponent();
    }

    private void AddReminder(object? sender, RoutedEventArgs e) => Reminder.Text = "Reminder added";
    private void ScheduleTomorrow(object? sender, RoutedEventArgs e) => Reminder.Text = "Reminder set for tomorrow";

    private void ToggleFilter(object? sender, RoutedEventArgs e)
    {
        if (sender is FilterChip chip)
            chip.IsSelected = !chip.IsSelected;
    }

    private void RemoveRecipient(object? sender, RoutedEventArgs e) => Recipient.IsVisible = false;
    private void AddRecipient(object? sender, RoutedEventArgs e) => Recipient.IsVisible = true;
}
