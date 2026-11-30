using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class BottomSheetSandboxContent : UserControl
{
    public BottomSheetSandboxContent()
    {
        InitializeComponent();
    }

    private void ChooseMeetingPoint(object? sender, RoutedEventArgs e) => MeetingSheet.IsOpen = true;

    private void DismissMeetingSheet(object? sender, RoutedEventArgs e) => MeetingSheet.IsOpen = false;

    private async void SelectMeetingPoint(object? sender, RoutedEventArgs e)
    {
        if (sender is not ListItem place)
            return;

        MeetingPoint.Text = $"Meeting point: {place.Content}";
        await MeetingSheet.State.HideAsync().AllowInterruption();
        if (!MeetingSheet.State.IsVisible)
            MeetingSheet.IsOpen = false;
    }
}
