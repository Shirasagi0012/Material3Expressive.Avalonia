using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;

namespace ControlCatalog.Pages.Native;

public partial class ButtonPage : UserControl
{
    private int _repeatCount;

    public ButtonPage()
    {
        InitializeComponent();
        BasicHeading.Tag = new CatalogSectionAnchor("section-basic", "Basics");
        AdvancedHeading.Tag = new CatalogSectionAnchor("section-advanced", "Customization");
    }

    private void OnRepeatIncrement(object? sender, RoutedEventArgs e)
    {
        _repeatCount++;
        RepeatCounterText.Text = $"Count: {_repeatCount}";
    }

    private void OnSortMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item)
            SortStatusText.Text = $"Selected: {item.Header}";
    }

    private void OnExportClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: string format })
            ExportStatusText.Text = $"Exported as {format}";
    }
}
