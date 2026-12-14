using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Catalog;
using Material3Expressive.Foundation.Overlays;
using Xunit;

namespace Catalog.Tests;

public sealed class DialogSamplesTests
{
    [AvaloniaFact]
    public void Escape_dismisses_the_inner_example_before_the_parent()
    {
        var samples = new DialogSamples();
        var window = new Window { Content = samples, Width = 680, Height = 580 };
        try
        {
            window.Show();
            var dialog = samples.FindControl<Dialog>("DemoDialog")!;
            var nested = samples.FindControl<Dialog>("DemoNestedDialog")!;
            Click("Open Dialog");
            Assert.True(dialog.IsOpen);
            Click("Open another dialog");
            Assert.True(nested.IsOpen);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "Escape");
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "Escape");
            Assert.False(nested.IsOpen);
            Assert.True(dialog.IsOpen);
            Click("Close");
            Assert.False(dialog.IsOpen);

            void Click(string caption)
            {
                var button = window.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, caption));
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
        }
        finally { window.Close(); }
    }
}
