using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Shared;

public partial class TooltipPage : UserControl
{
    public TooltipPage()
    {
        InitializeComponent();

        SharingHelp.State = new TooltipState(isPersistent: true);

        NativeHeading.Tag = new CatalogSectionAnchor("native-tooltip", "Native ToolTip");
        MaterialHeading.Tag = new CatalogSectionAnchor("tooltip-box", "TooltipBox");
    }

    private void DismissHelp(object? sender, RoutedEventArgs e) => SharingHelp.State.Dismiss();
}
