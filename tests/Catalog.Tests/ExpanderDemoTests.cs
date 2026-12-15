using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Material3Expressive.Catalog;
using Xunit;

namespace Catalog.Tests;

public sealed class ExpanderDemoTests
{
    [AvaloniaFact]
    public void SettingsListHasOneDividerBetweenAdjacentSections()
    {
        var window = Assert.IsType<ExpanderDemo>(DemoWindows.CreateMainWindow(["--expanders"]));
        try
        {
            window.Show();
            window.UpdateLayout();
            var wifi = Assert.Single(window.GetLogicalDescendants().OfType<Expander>(), e => Equals("Wi-Fi", e.Header));
            var list = Assert.IsType<StackPanel>(wifi.Parent);
            var sections = list.Children.OfType<Expander>().ToArray();
            Assert.Equal(4, sections.Length);
            Assert.Equal(new[] { 1, 1, 1, 0 }, sections.Select(section =>
                section.GetVisualDescendants().OfType<Separator>().Count(s => s.IsEffectivelyVisible)));
            Assert.Empty(list.Children.OfType<Separator>());
        }
        finally { window.Close(); }
    }
}
