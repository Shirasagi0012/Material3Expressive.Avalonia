using Avalonia.Controls;

namespace Material3Expressive.Catalog;

public partial class NavigationBarSamples : StackPanel
{
    public NavigationBarSamples()
    {
        InitializeComponent();
        AddHandler(Button.ClickEvent, BarSelection.OnClick);
    }
}
