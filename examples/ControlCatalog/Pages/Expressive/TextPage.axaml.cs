using Avalonia.Controls;

namespace ControlCatalog.Pages.Expressive;

public partial class TextPage : UserControl
{
    public TextPage()
    {
        InitializeComponent();
    }

    private void ShowHours(object? sender, EventArgs e) => Hours.IsVisible = true;
}
