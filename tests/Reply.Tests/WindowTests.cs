using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Material3Expressive.Components;
using Xunit;

namespace Reply.Tests;

public class WindowTests
{
    [AvaloniaFact]
    public void PermanentNavigationFitsInsideTheDrawersAvailableHeight()
    {
        var window = new MainWindow { Width = 1300, Height = 750 };
        try
        {
            window.Show();
            var drawer = window.FindControl<PermanentDrawerSheet>("DesktopDrawer")!;
            drawer.WindowInsets = new Thickness(0, 22, 0, 19);
            window.UpdateLayout();
            Assert.True(drawer.IsEffectivelyVisible);
            var content = Assert.IsAssignableFrom<Control>(drawer.Content);
            var bounds = new Rect(content.Bounds.Size).TransformToAABB(content.TransformToVisual(drawer)!.Value);
            Assert.Equal(22, bounds.Y);
            Assert.Equal(drawer.Bounds.Height - 19, bounds.Bottom);
        }
        finally { window.Close(); }
    }
}
