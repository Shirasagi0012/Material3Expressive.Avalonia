using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class FloatingActionButtonPage : UserControl
{
    private int _drafts;

    public FloatingActionButtonPage()
    {
        InitializeComponent();
    }

    private void NewDraft(object? sender, RoutedEventArgs e)
    {
        _drafts++;
        DraftCount.Text = _drafts == 1 ? "1 draft" : $"{_drafts} drafts";
    }

    private void ChangeMenu(object? sender, FabCheckedChangeRequestedEventArgs e) =>
        MenuToggle.IsChecked = e.IsChecked;

    private void CreateItem(object? sender, RoutedEventArgs e)
    {
        if (sender is FloatingActionButtonMenuItem item)
            CreatedItem.Text = $"{item.Content} created";
        MenuToggle.IsChecked = false;
    }
}
