using Avalonia.Controls;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Foundation;

public partial class ArrangementPage : UserControl
{
    public ArrangementPage() => InitializeComponent();

    private void OnFilterChanged(object? sender, IconCheckedChangeEventArgs e)
    {
        if (sender is ButtonGroupToggleAction filter)
            filter.IsChecked = e.Value;
    }
}
