using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;
using Path = Avalonia.Controls.Shapes.Path;

namespace Material3Expressive.Tests;

public class TextSelectionHandleThemeTests
{
    [AvaloniaFact]
    public void TouchCaret_UsesTheSelectorLayersLiveTheme()
    {
        var field = new TextBox { Text = "alpha beta", Margin = new Thickness(48) };
        var scope = new ThemeVariantScope { Child = field, RequestedThemeVariant = ThemeVariant.Dark };
        scope.Resources[MaterialTokens.Sys.Color.Primary] = Colors.Red;
        var window = Show(scope);
        try
        {
            var presenter = Presenter(field);
            var point = TextPoint(presenter, window, 2, rtl: false);
            using var tap = window.TouchBegin(point);
            window.TouchEnd(tap, point);
            Layout(window);

            Assert.Equal(2, field.CaretIndex);
            var caret = Assert.Single(VisibleHandles(window));
            Assert.Contains(":caret", caret.Classes);
            AssertAnchor(caret, window, 20, presenter.TranslatePoint(presenter.CursorRectangle.BottomLeft, window)!.Value);
            var path = Assert.Single(caret.GetVisualDescendants().OfType<Path>());
            Assert.InRange(path.Bounds.Width, 20, 21);
            Assert.InRange(path.Bounds.Height, 24.99, 25.01);
            var light = Assert.IsAssignableFrom<ISolidColorBrush>(path.Fill).Color;
            Assert.Equal(Primary(window), light);
            Assert.Equal(Colors.Red, Assert.IsAssignableFrom<ISolidColorBrush>(field.CaretBrush).Color);

            window.RequestedThemeVariant = ThemeVariant.Dark;
            Layout(window);
            var dark = Assert.IsAssignableFrom<ISolidColorBrush>(path.Fill).Color;
            Assert.NotEqual(light, dark);
            Assert.Equal(Primary(window), dark);

            window.Resources[MaterialTokens.Sys.Color.Primary] = Colors.Magenta;
            Layout(window);
            Assert.Equal(Colors.Magenta, Assert.IsAssignableFrom<ISolidColorBrush>(path.Fill).Color);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task TouchSelection_AnchorsToPhysicalRunEdges_AndEndCanBeDragged(bool rtl, bool rtlWindow)
    {
        var field = new TextBox
        {
            Text = rtl ? "אבגדה וזחטי" : "alpha beta",
            Margin = new Thickness(48),
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            ContextFlyout = null
        };
        var window = Show(field, rtlWindow ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        try
        {
            var presenter = Presenter(field);
            var point = TextPoint(presenter, window, 2, rtl);
            using (var hold = window.TouchBegin(point))
            {
                await Task.Delay(window.GetPlatformSettings()!.HoldWaitDuration + TimeSpan.FromMilliseconds(100));
                window.TouchEnd(hold, point);
            }
            Layout(window);
            Assert.Equal(field.Text[..5], field.SelectedText);

            var handles = VisibleHandles(window);
            Assert.Equal(2, handles.Length);
            var start = handles.Single(handle => handle.Classes.Contains(rtl ? ":end" : ":start"));
            var end = handles.Single(handle => handle != start);
            var first = presenter.TextLayout.HitTestTextRange(0, 1).Single();
            var last = presenter.TextLayout.HitTestTextRange(4, 1).Single();
            AssertAnchor(start, window, rtl ? 0 : 40, presenter.TranslatePoint(rtl ? first.BottomRight : first.BottomLeft, window)!.Value);
            var endPoint = presenter.TranslatePoint(rtl ? last.BottomLeft : last.BottomRight, window)!.Value;
            AssertAnchor(end, window, rtl ? 40 : 0, endPoint);

            // Press within the transparent padding and send the native handle its initial move.
            var grip = end.TranslatePoint(new Point(20, 34), window)!.Value;
            Assert.Contains(end, ((Visual)window.InputHitTest(grip)!).GetSelfAndVisualAncestors());
            var target = grip.WithX(grip.X + TextPoint(presenter, window, 8, rtl).X - endPoint.X);
            using var drag = window.TouchBegin(grip);
            window.TouchMove(drag, grip.WithX(grip.X + Math.Sign(target.X - grip.X)));
            window.TouchMove(drag, target);
            Layout(window);
            Assert.Equal(0, field.SelectionStart);
            Assert.Equal(8, field.SelectionEnd);
            window.TouchEnd(drag, target);
            Layout(window);
            Assert.Equal(field.Text[..8], field.SelectedText);
        }
        finally { window.Close(); }
    }

    private static Window Show(Control content, FlowDirection direction = FlowDirection.LeftToRight)
    {
        var window = new MotionTestWindow
        {
            Width = 420, Height = 220, RequestedThemeVariant = ThemeVariant.Light, FlowDirection = direction
        };
        window.Styles.Add(new MaterialTheme());
        window.Content = content;
        window.Show();
        Layout(window);
        return window;
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        using var frame = window.CaptureRenderedFrame();
    }

    private static TextPresenter Presenter(TextBox field) =>
        Assert.Single(field.GetVisualDescendants().OfType<TextPresenter>());

    private static TextSelectionHandle[] VisibleHandles(Window window) => window.GetVisualDescendants()
        .OfType<TextSelectionHandle>().Where(handle => handle.IsEffectivelyVisible).ToArray();

    private static Point TextPoint(TextPresenter presenter, Window window, int index, bool rtl)
    {
        var glyph = presenter.TextLayout.HitTestTextRange(index, 1).Single();
        var point = new Point(glyph.X + glyph.Width * (rtl ? .75 : .25), glyph.Center.Y);
        return presenter.TranslatePoint(point, window)!.Value;
    }

    private static void AssertAnchor(TextSelectionHandle handle, Window window, double offset, Point expected)
    {
        Assert.Equal(new Size(40, 40), handle.Bounds.Size);
        var indicator = handle.GetVisualDescendants().OfType<Border>().Single(part => part.Name == "PART_Indicator");
        Assert.Equal(new Point(offset, 0), indicator.Bounds.Center);
        var actual = handle.TranslatePoint(indicator.Bounds.Center, window)!.Value;
        Assert.InRange(Math.Abs(actual.X - expected.X), 0, 1);
        Assert.InRange(Math.Abs(actual.Y - expected.Y), 0, 1);
    }

    private static Color Primary(Window window)
    {
        Assert.True(window.TryFindResource(MaterialTokens.Sys.Color.Primary, window.ActualThemeVariant, out var color));
        return Assert.IsType<Color>(color);
    }
}
