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
using Material3Expressive.Foundation.Typography;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldEditingPaintTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CursiveSpacingKeepsTheEditorAndProjectedSelectionTogether(bool prefix)
    {
        using var clock = new MotionTestClockScope();
        const string text = "سلام 12";
        var field = new StateTextField
        {
            EditingState = new(text),
            LetterSpacing = 0,
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            OutputTransformation = prefix ? b => b.Insert(0, "A ") : null,
        };
        var window = DialogTests.Show(field, 120, width: 320);
        try
        {
            field.Focus();
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var natural = presenter.TextLayout.Width;
            foreach (var gap in new[] { .5, -.5, 0 })
            {
                field.LetterSpacing = gap;
                field.EditingState.Edit(b => b.Selection = new(text.Length, 5));
                window.UpdateLayout();
                var layout = presenter.TextLayout;
                Assert.Equal(natural + gap * (prefix ? 4 : 2), layout.Width, 6);
                Assert.Equal((prefix ? "A " : "") + text, presenter.DisplayedText);
                Assert.Equal(new TextSelection(text.Length, 5), field.EditingState.Selection);
                var range = Assert.Single(layout.HitTestTextRange(5, 2));
                var hit = layout.HitTestPoint(range.Center);
                Assert.InRange(hit.TextPosition, 5, 7);
                Assert.True(range.Width > 0);
            }
            field.PasswordChar = '•';
            window.UpdateLayout();
            Assert.DoesNotContain("سلام", presenter.DisplayedText);
            Assert.DoesNotContain("سلام", string.Concat(presenter.TextLayout.TextLines
                .SelectMany(l => l.TextRuns).Select(run => run.Text.ToString())));
            Assert.Equal(text, field.EditingState.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("native")]
    [InlineData("state")]
    [InlineData("secure")]
    public void FractionalEditorWidthKeepsRtlTextAndCaretInsideTheSamePhysicalEdge(string kind)
    {
        using var clock = new MotionTestClockScope();
        TextBox field = kind switch
        {
            "native" => new TextBox(),
            "state" => new StateTextField { LineLimits = TextFieldLineLimits.SingleLine },
            _ => new SecureTextField { TextObfuscationMode = TextObfuscationMode.Hidden }
        };
        field.Width = 151.75;
        field.MinWidth = 0;
        field.TextAlignment = TextAlignment.Start;
        field.FlowDirection = FlowDirection.RightToLeft;
        var window = DialogTests.Show(field, 120, width: 320);
        try
        {
            window.SetRenderScaling(4);
            field.Focus();
            window.KeyTextInput("12345");
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            foreach (var width in new[] { 151.75, 152, 150.25, 151.5 })
            {
                field.Width = width;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var line = Assert.Single(presenter.TextLayout.TextLines);
                var edge = width - field.Padding.Left - field.Padding.Right;
                Assert.Equal(edge, presenter.Bounds.Width);
                Assert.Equal(edge, presenter.TextLayout.MaxWidth);
                Assert.Equal(edge, line.Start + line.WidthIncludingTrailingWhitespace, 5);
                Assert.InRange(presenter.CursorRectangle.X, 0, edge);
                Assert.True(presenter.IsArrangeValid);
            }
        }
        finally { window.Close(); }
    }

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
    public void GradientCursorUsesTheEditorCanvasAcrossLines()
    {
        using var clock = new MotionTestClockScope();
        var field = new StateTextField
        {
            EditingState = new("ab\ncd"),
            CaretBlinkInterval = TimeSpan.Zero,
            CaretBrush = new LinearGradientBrush
            {
                StartPoint = RelativePoint.TopLeft,
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = [new(Colors.Red, 0), new(Colors.Red, .5), new(Colors.Blue, .5), new(Colors.Blue, 1)]
            }
        };
        var window = DialogTests.Show(field, 136, width: 320);
        try
        {
            window.SetRenderScaling(2);
            field.Focus();
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            foreach (var index in new[] { 2, 5 })
            {
                field.EditingState.Edit(b => b.Selection = new(index, index));
                presenter.ShowCaret();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal(2, presenter.TextLayout.TextLines.Count);
                var caret = presenter.CursorRectangle;
                var point = presenter.TranslatePoint(caret.TopLeft, window)!.Value;
                var x = (int)Math.Round(point.X * 2);
                var y = (int)Math.Round(point.Y * 2);
                using var frame = window.CaptureRenderedFrame()!;
                var color = index == 2 ? (255, 0, 0) : (0, 0, 255);
                Assert.Equal(color, RenderedPixels.PixelAt(frame, x, y + 4));
                Assert.Equal(color, RenderedPixels.PixelAt(frame, x, y + (int)(caret.Height * 2) - 4));
                Assert.NotEqual(color, RenderedPixels.PixelAt(frame, x + 2, y + 4));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SwitchingLineLimitsReleasesAndRestoresTheNativeScrollConstraints()
    {
        using var clock = new MotionTestClockScope();
        var field = new StateTextField
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 16, LineHeight = 24, LetterSpacing = 0,
            LineLimits = TextFieldLineLimits.SingleLine, Text = "Hi"
        };
        MaterialText.SetStyle(field, null);
        var window = DialogTests.Show(field, 196, width: 360);
        try
        {
            window.SetRenderScaling(4);
            window.UpdateLayout();
            var viewport = field.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "PART_ScrollViewer");
            var shortHeight = viewport.Bounds.Height;
            Assert.InRange(shortHeight, 16, 23.75);
            for (var i = 0; i < 2; i++)
            {
                field.LineLimits = TextFieldLineLimits.MultiLine(2, 3);
                window.UpdateLayout();
                Assert.Equal(48, viewport.MinHeight);
                Assert.Equal(72, viewport.MaxHeight);
                Assert.Equal(48, viewport.Bounds.Height);
                // BasicTextField remembers its line-break projection by editing state.
                field.EditingState = new TextFieldState("Hi\nHi\nHi\nHi\nHi");
                window.UpdateLayout();
                Assert.Equal(72, viewport.Bounds.Height);
                Assert.True(viewport.Extent.Height > viewport.Viewport.Height);
                field.Text = "Hi";
                window.UpdateLayout();
                field.LineLimits = TextFieldLineLimits.SingleLine;
                window.UpdateLayout();
                Assert.Equal(shortHeight, viewport.Bounds.Height);
                Assert.Equal(viewport.Viewport.Height, viewport.Extent.Height);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ShortSingleLineClipsAtTheFirstLineBottomInsideTheMinimumEditorSlot()
    {
        using var clock = new MotionTestClockScope();
        var field = new SecureTextField
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 16, LineHeight = 24, LetterSpacing = 0,
            TextObfuscationMode = TextObfuscationMode.Hidden, Text = "A😀B"
        };
        MaterialText.SetStyle(field, null);
        var window = DialogTests.Show(field, 144, width: 360);
        try
        {
            window.SetRenderScaling(4);
            window.UpdateLayout();
            var slot = field.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Editor");
            var scroll = field.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "PART_ScrollViewer");
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var original = field.Bounds;
            Assert.Equal(24, slot.Bounds.Height);
            Check(2.5, 19.25);
            field.VerticalContentAlignment = VerticalAlignment.Bottom;
            window.UpdateLayout();
            Check(4.75, 19.25);
            field.VerticalContentAlignment = VerticalAlignment.Top;
            window.UpdateLayout();
            Check(0, 19.25);
            field.VerticalContentAlignment = VerticalAlignment.Center;
            field.PasswordChar = 'م';
            window.UpdateLayout();
            var metrics = ((EditorTextLine)Assert.Single(presenter.TextLayout.TextLines)).MeasuredLine!.Value;
            var height = metrics.LineEdges(4).Bottom;
            Check(Math.Floor((24 - height) * 2 + .5) / 4, height);
            Assert.Equal(original, field.Bounds);
            field.PasswordChar = '•';
            window.UpdateLayout();
            Check(2.5, 19.25);

            void Check(double top, double height)
            {
                Assert.Equal(top, scroll.TranslatePoint(default, slot)!.Value.Y);
                Assert.Equal(height, scroll.Bounds.Height);
                Assert.Equal(height, presenter.Bounds.Height);
                Assert.Equal(scroll.Viewport.Height, scroll.Extent.Height);
                Assert.Equal(top, presenter.TranslatePoint(default, slot)!.Value.Y);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void StandaloneStyleTrimsTheLayoutSelectionAndCaretTogether(bool styled)
    {
        using var clock = new MotionTestClockScope();
        var field = new StateTextField
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 16, LineHeight = 24, LetterSpacing = .5,
            LineLimits = TextFieldLineLimits.SingleLine,
            EditingState = new("ABC123")
        };
        MaterialText.SetStyle(field, null);
        if (styled) field.EditingState.Edit(b => b.AddStyle(new() { FontWeight = FontWeight.Bold }, 0, 3));
        var window = DialogTests.Show(field, 120, width: 320);
        try
        {
            window.SetRenderScaling(1);
            field.Focus();
            field.EditingState.Edit(b => b.PlaceCursorAtEnd());
            window.UpdateLayout();
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var slot = field.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Editor");
            // MinTextLineHeight.wrapContentHeight and BiasAlignment round a 2.5 px tie up.
            Assert.Equal(19, presenter.TextLayout.Height);
            Assert.Equal(3, presenter.TranslatePoint(default, slot)!.Value.Y);
            window.SetRenderScaling(4);
            window.UpdateLayout();
            var layout = presenter.TextLayout;
            var line = Assert.Single(layout.TextLines);
            Assert.Equal(2.5, presenter.TranslatePoint(default, slot)!.Value.Y);
            Assert.Equal(15.25, line.Baseline);
            Assert.Equal(line.Baseline, layout.Baseline);
            Assert.Equal(19.25, layout.Height);
            Assert.Equal(layout.Height, line.Height);
            Assert.Equal(layout.Height, presenter.CursorRectangle.Height);
            Assert.Equal(layout.Height, Assert.Single(layout.HitTestTextRange(0, 5)).Height);

            // Re-applying an aggregate style changes the leading policy even at the same line height.
            MaterialText.SetStyle(field, new TextStyle { LineHeight = 24 });
            window.UpdateLayout();
            Assert.Equal(24, presenter.TextLayout.Height);
            Assert.Equal(24, presenter.CursorRectangle.Height);
            MaterialText.SetStyle(field, null);
            window.UpdateLayout();
            Assert.Equal(19.25, presenter.TextLayout.Height);

            field.LineLimits = TextFieldLineLimits.MultiLine();
            field.EditingState.SetTextAndPlaceCursorAtEnd("ABC\n123");
            // The fixed BasicTextField remembers the newline projection by state,
            // codepoint and output transformation, without using lineLimits as a key.
            Assert.Single(presenter.TextLayout.TextLines);
            field.EditingState = new TextFieldState(field.EditingState.Text);
            if (styled) field.EditingState.Edit(b => b.AddStyle(new() { FontWeight = FontWeight.Bold }, 0, 3));
            window.UpdateLayout();
            layout = presenter.TextLayout;
            Assert.Equal(2, layout.TextLines.Count);
            Assert.Equal(layout.Height, layout.TextLines.Sum(l => l.Height));
            Assert.Equal(layout.TextLines[0].Height, presenter.CursorRectangle.Y);
            Assert.Equal(layout.TextLines[1].Height, presenter.CursorRectangle.Height);
            Assert.Equal(4, layout.HitTestPoint(new Point(0, presenter.CursorRectangle.Center.Y)).TextPosition);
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

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectionHighlightSplitsLigaturesButOmitsPartialGraphemes(bool prefix)
    {
        using var clock = new MotionTestClockScope();
        var field = new StateTextField
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 16, LineHeight = 24, LetterSpacing = 0,
            SelectionBrush = Brushes.Red, CaretBrush = Brushes.Transparent,
            EditingState = new("office"),
            OutputTransformation = prefix ? b => b.Insert(0, "$") : null
        };
        MaterialText.SetStyle(field, null);
        var window = DialogTests.Show(field, 120, width: 320);
        try
        {
            window.SetRenderScaling(4);
            field.Focus();
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            // Fixed desktop Roboto at 4x. The native glyph covers [9.125,22.78125] DIP.
            var x = 4 + (prefix ? 8.9921875 : 0);
            Verify(1, 2, 9.125, 13.677083015441895);
            Verify(3, 2, 13.677083969116211, 18.22916603088379);
            Verify(1, 4, 9.125, 22.78125);
            field.EditingState.SetTextAndPlaceCursorAtEnd("Ae\u0301B");
            Verify(1, 2, 0, 0);
            Verify(3, 2, 0, 0);
            Verify(1, 3, 10.4375, 18.921875);

            void Verify(int start, int end, double left, double right)
            {
                field.EditingState.Edit(b => b.Selection = new(start, end));
                window.UpdateLayout();
                var pixels = OutputClusterForegroundTests.DrawPixels(presenter, 4);
                var row = pixels.AsSpan(4 * 4 * 72 * 4, 72 * 4);
                for (var i = 0; i < row.Length; ++i)
                {
                    // Skip just the two fractional edges. Every interior pixel is solid red.
                    if (i >= Math.Ceiling((x + left) * 4) && i < Math.Floor((x + right) * 4))
                        Assert.Equal(unchecked((int)0xffff0000), row[i]);
                    if (left == right || i + 1 <= (x + left) * 4 || i >= (x + right) * 4)
                        Assert.Equal(0, row[i]);
                }
                Assert.Equal(new TextSelection(start, end), field.EditingState.Selection);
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
