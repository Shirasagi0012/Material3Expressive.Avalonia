using Avalonia.Controls;
using Avalonia.Styling;

namespace Material3Expressive.Catalog;

public partial class GroupBoxDemo : Window
{
    public GroupBoxDemo()
    {
        InitializeComponent();
        DarkToggle.IsCheckedChanged += (_, _) =>
            RequestedThemeVariant = DarkToggle.IsChecked == true ? ThemeVariant.Dark : ThemeVariant.Light;
    }
}
