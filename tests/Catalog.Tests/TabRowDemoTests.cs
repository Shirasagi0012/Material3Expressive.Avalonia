using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Catalog;
using Xunit;

namespace Catalog.Tests;

public sealed class TabRowDemoTests
{
    [AvaloniaFact]
    public void MovingTheNativeTabStripRetainsTheSelectedPage()
    {
        var window = new TabRowDemo();
        try
        {
            window.Show();
            var placement = window.FindControl<ComboBox>("Placement")!;
            var pages = window.FindControl<TabControl>("Pages")!;
            Assert.Equal(Dock.Top, placement.SelectedItem);
            Assert.IsType<PageSlide>(pages.PageTransition);
            pages.SelectedIndex = 1;
            var drafts = Assert.IsType<TextBlock>(pages.SelectedContent);
            Assert.Equal("Saved drafts", drafts.Text);
            foreach (var dock in new[] { Dock.Left, Dock.Bottom, Dock.Right, Dock.Top })
            {
                placement.SelectedItem = dock;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal(dock, pages.TabStripPlacement);
                Assert.Same(drafts, pages.SelectedContent);
                Assert.Contains(drafts, pages.GetVisualDescendants());
                var strip = pages.GetVisualDescendants().OfType<Control>().Single(c => c.Name == "PART_TabRowSurface");
                Assert.Equal(dock, DockPanel.GetDock(strip));
                Assert.True(drafts.Bounds.Width > 0 && drafts.Bounds.Height > 0);
            }
        }
        finally { window.Close(); }
    }
}
