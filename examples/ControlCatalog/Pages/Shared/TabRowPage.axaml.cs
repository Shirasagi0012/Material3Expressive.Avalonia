using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Shared;

public partial class TabRowPage : UserControl
{
    public TabRowPage()
    {
        InitializeComponent();

        NativeHeading.Tag = new CatalogSectionAnchor("tab-control", "Native TabControl");
        MaterialHeading.Tag = new CatalogSectionAnchor("material-tab-row", "TabRow");
    }

    private void SelectTab(object? sender, RoutedEventArgs e)
    {
        if (sender is not TabRow row || e.Source is not Tab selected)
            return;

        row.SelectedIndex = row.Items.IndexOf(selected);
        foreach (var tab in row.Items.OfType<Tab>())
            tab.IsSelected = tab == selected;
    }
}
