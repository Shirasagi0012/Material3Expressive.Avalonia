using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using SmoothScroll.Avalonia.Controls;
using Xunit;

namespace Catalog.Tests;

public sealed class AppBarDemoTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BodyZoomAndTouchOverscrollAreIndependentAndReversible(bool inertia)
    {
        var window = new AppBarDemo();
        try
        {
            window.Show();
            Render();
            var controls = window.GetLogicalDescendants().ToArray();
            var viewer = Assert.Single(controls.OfType<ScrollViewer>());
            var presenter = Assert.IsType<ScrollViewerPresenter>(viewer.Presenter);
            var zoom = controls.OfType<CheckBox>().Single(item => Equals(item.Content, "Zoom (Ctrl + wheel)"));
            var stretch = controls.OfType<CheckBox>().Single(item => Equals(item.Content, "Touch overscroll"));
            Assert.False(AppBarScrollScope.GetIsOverscrollEnabled(viewer));
            Assert.False(presenter.IsZoomEnabled);
            stretch.IsChecked = true;
            Assert.True(AppBarScrollScope.GetIsOverscrollEnabled(viewer));
            Assert.False(presenter.IsZoomEnabled);
            zoom.IsChecked = true;
            Assert.True(presenter.IsZoomEnabled);
            viewer.IsScrollInertiaEnabled = inertia;
            Render();
            var point = viewer.TranslatePoint(new Point(50, 50), window)!.Value;
            window.MouseWheel(point, new Vector(0, 1), RawInputModifiers.Control);
            Render();
            Assert.True(presenter.ZoomFactor > 1);
            zoom.IsChecked = false;
            Render();
            Assert.Equal(1, presenter.ZoomFactor);
            Assert.True(AppBarScrollScope.GetIsOverscrollEnabled(viewer));
            stretch.IsChecked = false;
            Assert.False(AppBarScrollScope.GetIsOverscrollEnabled(viewer));
            Assert.Same(presenter, viewer.Presenter);
        }
        finally { window.Close(); }

        void Render()
        {
            for (var frame = 0; frame < 5; frame++)
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                using var capture = window.CaptureRenderedFrame();
            }
        }
    }
}
