using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using Xunit;

namespace Catalog.Tests;

public sealed class SnackbarDemoTests
{
    [AvaloniaFact]
    public void CompositeSlotReflowsOnToggleWithoutManualBaselineOffsets()
    {
        var window = new SnackbarDemo();
        try
        {
            window.Show();
            var text = window.FindControl<TextBlock>("CompositeText")!;
            var bar = text.FindAncestorOfType<Snackbar>()!;
            var content = Assert.IsType<Grid>(bar.Content);
            var toggle = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                button => Equals(button.Content, "Toggle custom message lines"));
            void Check(int lines)
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Null(MaterialTextBaseline.GetFirst(content));
                Assert.Null(MaterialTextBaseline.GetLast(content));
                Assert.Equal(lines, text.TextLayout.TextLines.Count);
                Assert.Equal(lines == 1 ? 48 : 68, bar.Bounds.Height);
                if (lines > 1)
                {
                    var y = text.TranslatePoint(default, bar)!.Value.Y;
                    Assert.Equal(30, y + Math.Floor(text.TextLayout.TextLines[0].Baseline + .5));
                }
            }
            Check(2);
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(1);
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(2);
        }
        finally { window.Close(); }
    }
}
