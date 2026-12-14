using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldEditingPaintTests
{
    [AvaloniaTheory]
    [InlineData(false, 1.5, false)]
    [InlineData(false, 4, false)]
    [InlineData(true, 4, false)]
    [InlineData(false, 4, true)]
    public void NativeBlinkControlsTheStrokeAtThePhysicalInsertionEdge(bool secure, double scale, bool rtl)
    {
        using var clock = new MotionTestClockScope();
        TextBox field = secure ? new SecureTextField() : new StateTextField();
        field.VerticalAlignment = VerticalAlignment.Center;
        if (rtl) field.FlowDirection = FlowDirection.RightToLeft;
        field.CaretBrush = Brushes.Blue;
        field.CaretBlinkInterval = TimeSpan.Zero;
        var window = DialogTests.Show(field, 120, width: 320);
        try
        {
            window.SetRenderScaling(scale);
            field.Focus();
            var input = rtl ? "אב" : "ab";
            window.KeyTextInput(input);
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            presenter.ShowCaret();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var caret = presenter.CursorRectangle;
            var origin = presenter.TranslatePoint(default, window)!.Value;
            var width = (int)Math.Floor(scale);
            var x = (int)Math.Round(origin.X * scale) + (int)Math.Round(caret.X * scale) - (rtl ? width : 0);
            var y = (int)((origin.Y + caret.Center.Y) * scale);
            using (var shown = window.CaptureRenderedFrame()!)
            {
                Assert.NotEqual((0, 0, 255), RenderedPixels.PixelAt(shown, x - 1, y));
                for (var i = 0; i < width; i++)
                    Assert.Equal((0, 0, 255), RenderedPixels.PixelAt(shown, x + i, y));
                Assert.NotEqual((0, 0, 255), RenderedPixels.PixelAt(shown, x + width, y));
            }
            presenter.HideCaret();
            using var hidden = window.CaptureRenderedFrame()!;
            Assert.NotEqual((0, 0, 255), RenderedPixels.PixelAt(hidden, x, y));
            Assert.Equal(caret, presenter.CursorRectangle);
            Assert.Equal(input, field.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReversedSelectionSpansTheFormattedLinesAndUpdatesItsBrush()
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("ab\ncd");
        var brush = new SolidColorBrush(Colors.Red);
        var field = new StateTextField
        {
            EditingState = state,
            SelectionBrush = brush,
            VerticalAlignment = VerticalAlignment.Center,
            OutputTransformation = b => b.Insert(0, "$")
        };
        var window = DialogTests.Show(field, 148, width: 320);
        try
        {
            window.SetRenderScaling(4);
            field.Focus();
            state.Edit(b => b.Selection = new(5, 1));
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            window.UpdateLayout();
            var origin = presenter.TranslatePoint(default, window)!.Value;
            var lines = presenter.TextLayout.HitTestTextRange(1, 4).ToArray();
            Assert.Equal(2, lines.Length);
            Verify((255, 0, 0));
            brush.Color = Colors.Blue;
            Verify((0, 0, 255));
            Assert.Equal(new TextSelection(5, 1), state.Selection);

            void Verify((int, int, int) expected)
            {
                using var image = window.CaptureRenderedFrame()!;
                foreach (var rect in lines)
                {
                    var x = (int)((origin.X + rect.Center.X) * 4);
                    var y = (int)((origin.Y + rect.Y + 1) * 4);
                    Assert.Equal(expected, RenderedPixels.PixelAt(image, x, y));
                }
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitTextOptionsRemainInControlOfTheEditor()
    {
        using var clock = new MotionTestClockScope();
        var editor = new StateTextField();
        if (OperatingSystem.IsWindows()) Assert.Equal(TextRenderingMode.Antialias, TextOptions.GetTextRenderingMode(editor));
        TextOptions.SetTextRenderingMode(editor, TextRenderingMode.Alias);
        var window = DialogTests.Show(editor);
        try
        {
            var presenter = editor.FindDescendantOfType<SecureTextPresenter>()!;
            Assert.Equal(TextRenderingMode.Unspecified, TextOptions.GetTextRenderingMode(presenter));
            Assert.Equal(TextRenderingMode.Alias, TextOptions.GetTextRenderingMode(editor));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OrdinaryTextBoxStillUsesTheNativePainter()
    {
        using var clock = new MotionTestClockScope();
        var field = new TextBox { Text = "draft", SelectionBrush = Brushes.Green, CaretBrush = Brushes.Red };
        var window = DialogTests.Show(field);
        try
        {
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            Assert.Same(field.SelectionBrush, presenter.SelectionBrush);
            Assert.Same(field.CaretBrush, presenter.CaretBrush);
            Assert.IsNotAssignableFrom<EditorTextLine>(Assert.Single(presenter.TextLayout.TextLines));
        }
        finally { window.Close(); }
    }
}
