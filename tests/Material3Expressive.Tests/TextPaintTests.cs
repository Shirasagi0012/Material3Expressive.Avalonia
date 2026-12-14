using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using Xunit;

namespace Material3Expressive.Tests;

public class TextPaintTests
{
    [AvaloniaFact]
    public void DirectOptionsEditedDuringProjectionSurviveItsRemoval()
    {
        var text = new TextBlock();
        TextOptions.SetTextHintingMode(text, TextHintingMode.Strong);
        MaterialText.SetTextOptions(text, new TextOptions
        {
            TextRenderingMode = TextRenderingMode.Alias, TextHintingMode = TextHintingMode.Light
        });
        Assert.Equal(TextRenderingMode.Alias, TextOptions.GetTextRenderingMode(text));
        Assert.Equal(TextHintingMode.Light, TextOptions.GetTextHintingMode(text));
        TextOptions.SetTextRenderingMode(text, TextRenderingMode.Antialias);
        text.ClearValue(MaterialText.TextOptionsProperty);
        Assert.Equal(TextRenderingMode.Antialias, TextOptions.GetTextRenderingMode(text));
        Assert.Equal(TextHintingMode.Strong, TextOptions.GetTextHintingMode(text));
    }

    [AvaloniaTheory]
    [InlineData("material")]
    [InlineData("native-metrics")]
    [InlineData("editor")]
    [InlineData("password")]
    public void ScopedOptionsMatchNativePixelsAndRestoreThePreviousMode(string kind)
    {
        using var clock = new MotionTestClockScope();
        Control text = kind switch
        {
            "password" => new SecureTextField { Text = "a8g", TextObfuscationMode = TextObfuscationMode.Hidden },
            "editor" => new StateTextField { EditingState = new("a8g\na8g\na8g") },
            _ => new MaterialTextBlock { Text = "a8g\na8g", UseNativeLineMetrics = kind == "native-metrics" },
        };
        var scope = new Border { Background = Brushes.White, Child = text };
        var window = DialogTests.Show(scope, 150, width: 220);
        try
        {
            var presenter = text.FindDescendantOfType<SecureTextPresenter>();
            var native = TextOptions.GetTextOptions(text);
            var presenterOptions = presenter is null ? default : TextOptions.GetTextOptions(presenter);
            var layout = Layout();
            var size = text.Bounds;
            var caret = (text as TextBox)?.CaretIndex;
            var gray = NativeFrame(TextRenderingMode.Antialias);
            var sharp = NativeFrame(TextRenderingMode.Alias);
            Assert.NotEqual(gray, sharp);
            TextOptions.SetTextOptions(text, native);
            if (presenter is not null) TextOptions.SetTextOptions(presenter, presenterOptions);
            var initial = Frame();
            SetMode(TextRenderingMode.Alias);
            Assert.Equal(sharp, Frame());
            SetMode(TextRenderingMode.Antialias);
            Assert.Equal(gray, Frame());
            MaterialText.SetStyle(scope, null);
            Assert.Equal(initial, Frame());
            Assert.Equal(native, TextOptions.GetTextOptions(text));
            if (presenter is not null) Assert.Equal(presenterOptions, TextOptions.GetTextOptions(presenter));
            Assert.Equal(size, text.Bounds);
            Assert.Equal(caret, (text as TextBox)?.CaretIndex);
            Assert.Same(layout, Layout());
            if (kind == "password")
                Assert.DoesNotContain(Layout().TextLines.SelectMany(l => l.TextRuns).OfType<ShapedTextRun>(),
                    run => run.Text.Span.Contains('a'));

            TextLayout Layout() => presenter?.TextLayout ?? ((TextBlock)text).TextLayout;
            void SetMode(TextRenderingMode mode) =>
                MaterialText.SetStyle(scope, new() { TextOptions = new TextOptions { TextRenderingMode = mode } });
            byte[] NativeFrame(TextRenderingMode mode)
            {
                TextOptions.SetTextRenderingMode(text, mode);
                if (presenter is not null) TextOptions.SetTextRenderingMode(presenter, mode);
                return Frame();
            }

            byte[] Frame()
            {
                window.UpdateLayout();
                using var frame = window.CaptureRenderedFrame()!;
                using var pixels = frame.Lock();
                var bytes = new byte[pixels.RowBytes * pixels.Size.Height];
                Marshal.Copy(pixels.Address, bytes, 0, bytes.Length);
                return bytes;
            }
        }
        finally { window.Close(); }
    }
}
