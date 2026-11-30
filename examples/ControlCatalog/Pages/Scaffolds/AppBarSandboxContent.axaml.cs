using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Scaffolds;

public partial class AppBarSandboxContent : UserControl
{
    public AppBarSandboxContent()
    {
        InitializeComponent();
    }

    private void GoToFirst(object? sender, RoutedEventArgs e) => Trail.ScrollToHome();

    private void GoToLast(object? sender, RoutedEventArgs e) => Trail.ScrollToEnd();
}
