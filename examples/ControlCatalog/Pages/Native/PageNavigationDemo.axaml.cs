using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Native;

public partial class PageNavigationDemo : UserControl
{
    public PageNavigationDemo()
    {
        InitializeComponent();
    }

    private async void ShowTrails(object? sender, RoutedEventArgs e)
    {
        TrailDrawer.IsOpen = false;
        await TrailNavigation.PopToRootAsync();
    }

    private async void ShowTrail(object? sender, RoutedEventArgs e)
    {
        TrailDrawer.IsOpen = false;
        if (TrailNavigation.StackDepth == 1)
        {
            var template = (IDataTemplate)Resources["TrailDetail"]!;
            await TrailNavigation.PushAsync((ContentPage)template.Build(null)!);
        }
    }
}
