using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;

namespace ControlCatalog.Pages.Expressive;

public partial class DatePickerPage : UserControl
{
    private DateOnly? _dueDate;

    public DatePickerPage()
    {
        InitializeComponent();
        AppointmentDate.IsDateSelectable = static date =>
            date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
    }

    private void OpenCalendar(object? sender, RoutedEventArgs e)
    {
        DraftDate.State = new DatePickerState(_dueDate);
        CalendarDialog.IsOpen = true;
    }

    private void ApplyDate(object? sender, RoutedEventArgs e)
    {
        if (DraftDate.SelectedDate is not { } selected)
            return;

        _dueDate = selected;
        DueDate.Text = selected.ToString("D");
        CalendarDialog.IsOpen = false;
    }

    private void CancelDate(object? sender, RoutedEventArgs e) => CalendarDialog.IsOpen = false;
    private void DismissCalendar(object? sender, DismissRequestedEventArgs e) => CalendarDialog.IsOpen = false;
}
