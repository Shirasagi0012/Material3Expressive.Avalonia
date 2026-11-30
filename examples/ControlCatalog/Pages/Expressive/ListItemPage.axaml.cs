using Avalonia.Controls;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class ListItemPage : UserControl
{
    public ListItemPage()
    {
        InitializeComponent();
    }

    private void ChangeAlert(object? sender, ListItemCheckedChangeEventArgs e)
    {
        if (sender is SegmentedListItem row)
            row.IsChecked = e.Value;
    }
}
