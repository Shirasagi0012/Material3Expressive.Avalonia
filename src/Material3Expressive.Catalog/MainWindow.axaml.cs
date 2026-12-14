using Avalonia.Controls;

namespace Material3Expressive.Catalog;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DemoLinks.Children.AddRange(DemoWindows.Buttons(this));
        InitializeRailDiagnostics();
    }
}
