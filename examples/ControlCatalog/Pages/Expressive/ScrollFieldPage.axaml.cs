using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class ScrollFieldPage : UserControl
{
    private ScrollFieldPosition? _position;

    public ScrollFieldPage()
    {
        InitializeComponent();
        Minutes.State = new ScrollFieldState(itemCount: 60, index: 15);
    }

    private async void GoToMinute(object? sender, RoutedEventArgs e) =>
        await Minutes.State!.AnimateScrollToOptionAsync(45);

    private void SavePosition(object? sender, RoutedEventArgs e)
    {
        _position = Minutes.State!.CapturePosition();
        RestoreButton.IsEnabled = true;
    }

    private void RestorePosition(object? sender, RoutedEventArgs e)
    {
        if (_position is { } saved)
            Minutes.State = ScrollFieldState.Restore(60, saved);
    }
}
