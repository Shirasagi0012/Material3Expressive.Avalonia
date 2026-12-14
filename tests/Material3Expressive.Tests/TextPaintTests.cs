using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using Xunit;

namespace Material3Expressive.Tests;

public class TextPaintTests
{
    // Reference SkParagraph "Hi", 24 sp Roboto, (48, 3) shadow at 1x and
    // 2x. Hash row-major (255 - blue) over [45,120) x [0,70) at resolution.
    // Hard shadows use the backend's native grayscale, see Text/INTERNALS.md.
    [AvaloniaTheory]
    [InlineData(1, 0, 60, 20, 79, 37, 165, 31611, null)]
    [InlineData(1, .25, 60, 20, 79, 37, 165, 32092, "279926281e4e93af65c0a4e9dd9a91455fdf4397904141c2bd5c7dcc35e2fc49")]
    [InlineData(1, 1, 58, 18, 81, 39, 441, 32090, "c906691906cbd471a67f5c4e0f581f160e45d33527840ed3f02beeebf3f63b14")]
    [InlineData(1, 2, 55, 16, 83, 42, 755, 31688, "5ff15d74a707f61d29583bf05da80a83504c701ecccb4338d5524063922e696e")]
    [InlineData(1, 4, 50, 11, 88, 46, 1301, 31525, "5d2449e11a823e3169f4e0ea17ae3c48f631691cacdd17a927f928143f2bb1f0")]
    [InlineData(2, 0, 120, 41, 158, 75, 595, 126588, null)]
    [InlineData(2, .25, 119, 40, 159, 76, 870, 127994, "f9bd05fe976bfe10b274195a41e1265b0fbc4107cef96e499fa35491c108c535")]
    [InlineData(2, 1, 115, 36, 163, 80, 1917, 128023, "49585e8ce180284d5565d2f380475b6437f82c4b05a6334c19282bf7e69af01c")]
    [InlineData(2, 2, 110, 31, 168, 85, 3027, 126941, "5b504326e45b353b84d4a0d00a07c38b6158dc34d8628788a8a0226e1af60311")]
    [InlineData(2, 4, 101, 24, 176, 92, 4840, 125994, "e4c6f394f54759a23c77def881fc0be6e820ab7cdf6024b3be4843edbcb38de0")]
    public void GlyphShadowTracksDesktopOffsetAndSpread(int scale, double sigma, int left, int top, int right, int bottom,
        int count, int density, string? referenceMask)
    {
        using var clock = new MotionTestClockScope();
        var text = new MaterialTextBlock
        {
            Text = "Hi", FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 24, LetterSpacing = 0, Foreground = Brushes.Black, ClipToBounds = false,
        };
        var scope = new Border { Background = Brushes.White, Padding = new Thickness(10, 12, 0, 0), Child = text };
        var window = DialogTests.Show(scope, 70, width: 120);
        try
        {
            window.SetRenderScaling(scale);
            window.UpdateLayout();
            var layout = text.TextLayout;
            var size = text.DesiredSize;
            using var clean = window.CaptureRenderedFrame()!;
            var shadow = new TextShadow { Color = Colors.Red, Offset = new(48, 3), BlurRadius = sigma };
            MaterialText.SetStyle(scope, new() { Shadow = shadow });
            using var frame = window.CaptureRenderedFrame()!;
            var marks = new List<(int X, int Y, int Ink)>();
            var mask = new byte[75 * 70 * scale * scale];
            var index = 0;
            for (var y = 0; y < frame.PixelSize.Height; ++y)
            for (var x = 45 * scale; x < frame.PixelSize.Width; ++x)
            {
                var (r, g, b) = RenderedPixels.PixelAt(frame, x, y);
                mask[index++] = (byte)(255 - b);
                if (b == 255) continue;
                Assert.Equal(255, r);
                Assert.Equal(g, b);
                marks.Add((x, y, 255 - g));
            }
            Assert.NotEmpty(marks);
            var bounds = (marks.Min(p => p.X), marks.Min(p => p.Y), marks.Max(p => p.X), marks.Max(p => p.Y));
            var message = $"got {bounds}, ink={marks.Sum(p => p.Ink)}, peak={marks.Max(p => p.Ink)}, count={marks.Count}";
            TestContext.Current.TestOutputHelper?.WriteLine(message);
            if (OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64)
            {
                if (referenceMask is not null)
                    Assert.Equal(referenceMask, Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(mask)));
                Assert.InRange(marks.Sum(p => p.Ink), density * .97, density * 1.03);
            }
            Assert.True(Math.Abs(bounds.Item1 - left) <= 1 && Math.Abs(bounds.Item2 - top) <= 1 &&
                Math.Abs(bounds.Item3 - right) <= 1 && Math.Abs(bounds.Item4 - bottom) <= 1, message);
            // Compare with the covered pixels of the SkParagraph samples, too.
            // 2x at .25 DIP has the same peak as a hard shadow but 870 vs 595 pixels.
            Assert.InRange(marks.Count, count * .98, count * 1.02);
            if (sigma == 4)
            {
                // A negative offset guarantees ink above the top edge at both scales.
                MaterialText.SetShadow(text, shadow with { Offset = new(48, -4) });
                using var unbounded = window.CaptureRenderedFrame()!;
                var outside = Enumerable.Range(left, right - left)
                    .First(x => RenderedPixels.PixelAt(unbounded, x, 12 * scale - 1).B < 255);
                text.ClipToBounds = true;
                using var clipped = window.CaptureRenderedFrame()!;
                Assert.Equal((255, 255, 255), RenderedPixels.PixelAt(clipped, outside, 12 * scale - 1));
                text.ClipToBounds = false;
                text.ClearValue(MaterialText.ShadowProperty);
            }
            Assert.Same(layout, text.TextLayout);
            Assert.Equal(size, text.DesiredSize);
            MaterialText.SetStyle(text, new() { Shadow = TextShadow.None });
            using var restored = window.CaptureRenderedFrame()!;
            Assert.Equal(Pixels(clean), Pixels(restored));
            MaterialText.SetStyle(text, null);
            using var resumed = window.CaptureRenderedFrame()!;
            Assert.Equal(Pixels(frame), Pixels(resumed));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void BlurredInlineShadowSkipsEmbeddedControlsAndSurvivesImmediateRendering()
    {
        using var clock = new MotionTestClockScope();
        var icon = new Border { Background = Brushes.Blue, Width = 30, Height = 16 };
        var text = new MaterialTextBlock { FontSize = 24, Foreground = Brushes.Black, Background = Brushes.White };
        text.Inlines!.Add(new InlineUIContainer(icon));
        text.Inlines.Add(new Run("Hi") { BaselineAlignment = BaselineAlignment.Superscript });
        MaterialText.SetShadow(text, new() { Color = Colors.Red, BlurRadius = 1, Offset = new(70, 0) });
        var window = DialogTests.Show(text, 64, width: 160);
        try
        {
            using var frame = window.CaptureRenderedFrame()!;
            Check(frame);
            using var image = new RenderTargetBitmap(new(160, 64));
            image.Render(text);
            using var copy = new WriteableBitmap(image.PixelSize, image.Dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);
            using (var buffer = copy.Lock()) image.CopyPixels(buffer);
            Check(copy);

            void Check(WriteableBitmap bitmap)
            {
                var center = icon.TranslatePoint(new Point(15, 8), text)!.Value;
                Assert.Equal((0, 0, 255), RenderedPixels.PixelAt(bitmap, (int)center.X, (int)center.Y));
                Assert.Equal((255, 255, 255), RenderedPixels.PixelAt(bitmap, (int)center.X + 70, (int)center.Y));
                Assert.Contains(Enumerable.Range(0, 48), y => Enumerable.Range(100, 31)
                    .Any(x => RenderedPixels.PixelAt(bitmap, x, y) is { R: 255, B: < 200 }));
            }
        }
        finally { window.Close(); }
    }

    [Fact]
    public void TextShadowRejectsInvalidPhysicalInputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextShadow { BlurRadius = -.5 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextShadow { BlurRadius = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextShadow { BlurRadius = double.MaxValue });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextShadow { Offset = new(0, double.PositiveInfinity) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextShadow { Offset = new(double.NaN, 0) });
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void InlineBackgroundPrecedesGlyphShadowAndUnmovedHardShadowHasNoInk(bool nativeMetrics)
    {
        using var clock = new MotionTestClockScope();
        var text = new MaterialTextBlock { FontSize = 24, UseNativeLineMetrics = nativeMetrics };
        var run = new Run("Hi")
        {
            Foreground = new SolidColorBrush(Color.FromUInt32(0x80000000)),
            TextDecorations = TextDecorations.Strikethrough,
        };
        text.Inlines!.Add(run);
        var window = DialogTests.Show(new Border { Background = Brushes.White, Child = text }, 60, width: 110);
        try
        {
            using var clean = window.CaptureRenderedFrame()!;
            MaterialText.SetShadow(text, new() { Color = Colors.Red });
            using var zero = window.CaptureRenderedFrame()!;
            Assert.Equal(Pixels(clean), Pixels(zero));

            run.Background = Brushes.Lime;
            window.UpdateLayout();
            MaterialText.SetShadow(text, new() { Color = Colors.Red, Offset = new(3, 0) });
            using var changed = window.CaptureRenderedFrame()!;
            // SkParagraph: a 3 px offset paints red over the green background.
            Assert.Contains(Enumerable.Range(5, 23), y => Enumerable.Range(4, 12)
                .Any(x => RenderedPixels.PixelAt(changed, x, y) is { R: > 100, B: 0 }));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void EditorShadowUsesOnlyProjectedRunsWithoutReplacingSelectionOrLayout(bool password)
    {
        using var clock = new MotionTestClockScope();
        TextBox editor = password
            ? new SecureTextField { Text = "ABC", TextObfuscationMode = TextObfuscationMode.Hidden }
            : new StateTextField { EditingState = new("ABC\nABC\nABC") };
        var window = DialogTests.Show(editor, 140, width: 220);
        try
        {
            editor.SelectionStart = 0;
            editor.SelectionEnd = 2;
            window.UpdateLayout();
            var presenter = editor.FindDescendantOfType<SecureTextPresenter>()!;
            var before = presenter.TextLayout;
            Assert.Equal(password ? 1 : 3, before.TextLines.Count);
            using var clean = window.CaptureRenderedFrame()!;
            MaterialText.SetShadow(editor, new() { Color = Colors.Red, Offset = new(95, 0) });
            using var frame = window.CaptureRenderedFrame()!;
            Assert.NotEqual(Pixels(clean), Pixels(frame));
            var origin = presenter.TranslatePoint(default, window)!.Value;
            var y = origin.Y;
            foreach (var line in before.TextLines)
            {
                var row = (int)y;
                Assert.Contains(Enumerable.Range(row, (int)line.Height), py =>
                    Enumerable.Range((int)origin.X + 94, 52).Any(px =>
                        RenderedPixels.PixelAt(frame, px, py) is { R: > 210, B: < 170 }));
                y += line.Height;
            }
            Assert.Same(before, presenter.TextLayout);
            Assert.Equal((0, 2), (editor.SelectionStart, editor.SelectionEnd));
            if (password)
            {
                editor.Text = "xyz";
                editor.SelectionStart = 0;
                editor.SelectionEnd = 2;
                window.UpdateLayout();
                using var replaced = window.CaptureRenderedFrame()!;
                Assert.Equal(Pixels(frame), Pixels(replaced));
            }
            editor.ClearValue(MaterialText.ShadowProperty);
            using var removed = window.CaptureRenderedFrame()!;
            Assert.Equal(Pixels(clean), Pixels(removed));
        }
        finally { window.Close(); }
    }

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
                return Pixels(frame);
            }
        }
        finally { window.Close(); }
    }

    private static byte[] Pixels(WriteableBitmap frame)
    {
        using var pixels = frame.Lock();
        var bytes = new byte[pixels.RowBytes * pixels.Size.Height];
        Marshal.Copy(pixels.Address, bytes, 0, bytes.Length);
        return bytes;
    }
}
