using Avalonia.Controls;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class SurfacePage : UserControl
{
    public SurfacePage()
    {
        InitializeComponent();
    }

    private void ChangePin(object? sender, SurfaceCheckedChangeEventArgs e)
    {
        Pin.IsChecked = e.Value;
        PinStatus.Text = e.Value ? "Workspace pinned" : "Pin workspace";
    }
}
