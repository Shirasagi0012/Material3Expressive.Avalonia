using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;

namespace ControlCatalog.Pages.Expressive;

public partial class TimePickerPage : UserControl
{
    private TimeOnly _reminder = new(9, 0);

    public TimePickerPage()
    {
        InitializeComponent();
        AlarmDial.State = new TimePickerState(7, 30, is24Hour: false);
    }

    private void OpenReminder(object? sender, RoutedEventArgs e)
    {
        DraftTime.State = new TimePickerState(_reminder.Hour, _reminder.Minute, is24Hour: true);
        ReminderDialog.IsOpen = true;
    }

    private void ApplyReminder(object? sender, RoutedEventArgs e)
    {
        _reminder = DraftTime.SelectedTime;
        Reminder.Text = $"Reminder at {_reminder:HH:mm}";
        ReminderDialog.IsOpen = false;
    }

    private void CancelReminder(object? sender, RoutedEventArgs e) => ReminderDialog.IsOpen = false;
    private void DismissReminder(object? sender, DismissRequestedEventArgs e) => ReminderDialog.IsOpen = false;
}
