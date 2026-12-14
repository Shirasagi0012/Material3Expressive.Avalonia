using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Xunit;

namespace Catalog.Tests;

public sealed class AlertDialogDemoTests
{
    [AvaloniaFact]
    public void CustomDialogPreviewsResetsAndCommitsOneBackRequest()
    {
        var window = new AlertDialogDemo();
        try
        {
            window.Show();
            Click("Open custom basic dialog");
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var basic = window.FindControl<BasicAlertDialog>("Basic")!;
            var slider = window.GetVisualDescendants().OfType<Slider>().Single();
            Assert.True(basic.IsOpen);
            var requests = 0;
            basic.DismissRequested += (_, _) => requests++;
            slider.Value = .5;
            Click("Reset");
            Assert.Equal(0, slider.Value);
            Assert.True(basic.IsOpen);
            Assert.Equal(0, requests);
            slider.Value = .7;
            Click("Go back");
            Assert.False(basic.IsOpen);
            Assert.Equal(1, requests);
            Assert.Equal(0, slider.Value);
        }
        finally { window.Close(); }

        void Click(string caption) => window.GetVisualDescendants().OfType<Button>()
            .Single(b => Equals(b.Content, caption)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
