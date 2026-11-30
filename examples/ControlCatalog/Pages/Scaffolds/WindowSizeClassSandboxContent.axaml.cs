using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class WindowSizeClassSandboxContent : UserControl
{
    public WindowSizeClassSandboxContent()
    {
        InitializeComponent();
    }

    private void OnResize(object? sender, SizeChangedEventArgs e) => UpdateClasses();
    private void ChangePosture(object? sender, RoutedEventArgs e) => UpdateClasses();

    private void UpdateClasses()
    {
        if (TopLevel.GetTopLevel(this) is not { } window)
            return;

        var size = WindowSizeClass.Calculate(window);
        var posture = new WindowPosture(isTabletop: Tabletop.IsChecked == true);
        var adaptive = WindowAdaptiveInfo.Calculate(window, posture);
        var directive = PaneScaffoldDirective.Calculate(adaptive);

        StandardClasses.Text = $"Standard: {size.WidthSizeClass} width, {size.HeightSizeClass} height";
        AdaptiveWidth.Text = $"Adaptive: {adaptive.WindowSizeClass.WidthSizeClass} width";
        Partitions.Text = $"Pane capacity: {directive.MaxHorizontalPartitions} × {directive.MaxVerticalPartitions}";
    }
}
