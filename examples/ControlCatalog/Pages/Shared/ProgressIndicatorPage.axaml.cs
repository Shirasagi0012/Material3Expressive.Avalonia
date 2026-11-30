using Avalonia.Controls;
using ControlCatalog.Models;

namespace ControlCatalog.Pages.Shared;

public partial class ProgressIndicatorPage : UserControl
{
    public ProgressIndicatorPage()
    {
        InitializeComponent();

        NativeHeading.Tag = new CatalogSectionAnchor("progress-bar", "Native ProgressBar");
        MaterialHeading.Tag = new CatalogSectionAnchor("material-indicators", "Material Indicators");
    }
}
