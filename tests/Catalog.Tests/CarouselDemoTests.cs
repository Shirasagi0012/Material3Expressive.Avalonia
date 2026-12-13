using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using SmoothScroll.Avalonia.Controls;
using Xunit;

namespace Catalog.Tests;

public sealed class CarouselDemoTests
{
    [AvaloniaFact]
    public void MultiAspectExamplesFollowTheThemePresenterWithoutLocalTemplates()
    {
        var window = new CarouselDemo();
        try
        {
            window.Show();
            Render();
            foreach (var name in new[] { "HorizontalViewer", "VerticalViewer", "GridViewer" })
            {
                var viewer = window.FindControl<ScrollViewer>(name)!;
                var presenter = Assert.IsType<ScrollViewerPresenter>(viewer.Presenter);
                var item = viewer.GetVisualDescendants().OfType<MultiAspectCarouselItem>().First();
                var before = item.ActualDrawInfo;
                Assert.True(before.Size > 0, name);
                presenter.ScrollTo(name == "VerticalViewer" ? new(0, 32) : new(32, 0), isAnimated: false);
                Render();
                Assert.True(item.ActualDrawInfo.Size < before.Size, name);
                Assert.True(item.ActualDrawInfo.Parallax > 0, name);
            }
        }
        finally { window.Close(); }

        void Render()
        {
            for (var i = 0; i < 4; i++)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                using var frame = window.CaptureRenderedFrame();
            }
        }
    }
}
