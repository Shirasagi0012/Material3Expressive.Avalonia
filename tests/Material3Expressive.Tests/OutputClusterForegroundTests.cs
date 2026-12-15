using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class OutputClusterForegroundTests
{
    [AvaloniaTheory]
    [InlineData(1, 255, 56, false)]
    [InlineData(1, 128, 56, false)]
    [InlineData(2, 255, 56, false)]
    [InlineData(2, 128, 56, false)]
    [InlineData(2, 0, 56, false)]
    [InlineData(2, 255, 24, false)]
    [InlineData(2, 255, 24, true)]
    public void CombiningMarkReplacesOnlyItsByteProportionalSliceOfTheShapedGlyph(
        int scale, int alpha, int lineHeight, bool insertMark)
    {
        const string text = "e\u0301";
        var color = Color.FromArgb((byte)alpha, 255, 0, 0);
        var field = new StateTextField
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 40,
            LineHeight = lineHeight,
            Foreground = Brushes.Black,
            EditingState = new(insertMark ? "e" : text)
        };
        if (insertMark) field.OutputTransformation = b => b.Insert(1, "\u0301");
        var window = DialogTests.Show(field);
        try
        {
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var line = presenter.TextLayout.TextLines[0];
            var original = Assert.Single(line.TextRuns.OfType<ShapedTextRun>());
            var width = line.Width;
            // For one fitting shaping run Core scales ascent and descent to the requested line height.
            var clipTop = (3 + line.Baseline - lineHeight * original.Baseline / original.TextMetrics.LineHeight) * scale;
            var clipBottom = clipTop + (lineHeight + Math.Max(0, lineHeight - original.TextMetrics.LineHeight)) * scale;
            var plain = DrawPixels(presenter, scale);
            ApplyColor(0);
            var colored = DrawPixels(presenter, scale);
            ApplyColor(1);
            var partial = DrawPixels(presenter, scale);
            Assert.Equal(width, presenter.TextLayout.TextLines[0].Width);

            // Pinned SkParagraph cuts this cluster after the one-byte base. The mark uses two bytes.
            // Both reference images use the same native glyph, font and rasterizer as the partial span.
            var cut = (4 + width / 3) * scale;
            var changedLeft = false;
            var changedRight = false;
            var clippedInk = false;
            for (var y = 0; y < 64 * scale; y++)
            for (var x = 4 * scale; x + 0.5 < (4 + width) * scale; x++)
            {
                var i = y * 72 * scale + x;
                var onLeft = x + 0.5 < cut;
                if (plain[i] != colored[i])
                {
                    changedLeft |= onLeft;
                    changedRight |= !onLeft;
                }
                var insideHeight = y + 0.5 >= clipTop && y + 0.5 < clipBottom;
                clippedInk |= !insideHeight && plain[i] != 0;
                var expected = insideHeight ? (onLeft ? plain[i] : colored[i]) : 0;
                if (expected != partial[i])
                    Assert.Fail($"Pixel ({x}, {y}) was {partial[i]:X8}, expected {expected:X8}, cut at {cut}.");
            }
            Assert.True(changedLeft && changedRight, "Both sides of the clip must contain visible glyph ink.");
            Assert.Equal(lineHeight == 24, clippedInk);

            void ApplyColor(int start) => field.OutputTransformation = b =>
            {
                if (insertMark) b.Insert(1, "\u0301");
                b.AddStyle(new() { Foreground = color }, start, b.Length);
            };
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ASecondCombiningMarkHasItsOwnForegroundWithoutChangingTheShapedRun()
    {
        var field = new StateTextField
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 40,
            LineHeight = 56,
            Foreground = Brushes.Black,
            EditingState = new("e\u0301\u0308")
        };
        var window = DialogTests.Show(field);
        try
        {
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var plain = DrawPixels(presenter, 2);
            var line = presenter.TextLayout.TextLines[0];
            var width = line.Width;
            var glyphs = Assert.Single(line.TextRuns.OfType<ShapedTextRun>()).ShapedBuffer;
            Assert.Equal(2, glyphs.Length);
            var cut = (4 + glyphs[0].GlyphAdvance / 3) * 2;

            // Skia's glyph gamma depends on foreground color even for opaque brushes.
            // Use the native full-color raster for each region, including edge alpha.
            field.OutputTransformation = b => b.AddStyle(new() { Foreground = Colors.Red }, 0, b.Length);
            var red = DrawPixels(presenter, 2);
            field.OutputTransformation = b => b.AddStyle(new() { Foreground = Colors.Blue }, 0, b.Length);
            var blue = DrawPixels(presenter, 2);
            // Removing the second mark changes the accent's position in this face.
            // Locate the empty row between the two marks on the unmodified raster.
            const int stride = 144;
            var top = Array.FindIndex(plain, pixel => pixel != 0) / stride;
            var gap = Enumerable.Range(top, plain.Length / stride - top)
                .First(row => !plain.AsSpan(row * stride, stride).ContainsAnyExcept(0));

            field.OutputTransformation = b =>
            {
                b.AddStyle(new() { Foreground = Colors.Red }, 1, 2);
                b.AddStyle(new() { Foreground = Colors.Blue }, 2, 3);
            };
            var colored = DrawPixels(presenter, 2);
            Assert.Equal(width, presenter.TextLayout.TextLines[0].Width);
            // Roboto shapes e + acute as é. The separate diaeresis sits entirely above it.
            var mark = false;
            var accent = false;
            var black = false;
            for (var i = 0; i < colored.Length; i++)
            {
                var x = i % stride;
                var y = i / stride;
                var expected = y < gap ? blue[i] : x + .5 < cut ? plain[i] : red[i];
                if (expected != colored[i])
                    Assert.Fail($"Pixel ({x}, {y}) was {colored[i]:X8}, expected {expected:X8}.");
                if (expected == 0) continue;
                if (y < gap) mark = true;
                else if (x + .5 < cut) black = true;
                else accent = true;
            }
            Assert.True(mark && accent && black);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void WindowCompositorUsesAHardClipWhileKeepingGlyphAntialiasing()
    {
        var field = new StateTextField
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 40,
            LineHeight = 56,
            Foreground = Brushes.Black,
            Focusable = false,
            EditingState = new("e\u0301")
        };
        var window = DialogTests.Show(field);
        try
        {
            var plain = Frame();
            field.OutputTransformation = b => b.AddStyle(new() { Foreground = Colors.Red }, 0, 2);
            var red = Frame();
            field.OutputTransformation = b => b.AddStyle(new() { Foreground = Colors.Red }, 1, 2);
            var partial = Frame();
            var originalInk = 0;
            var coloredInk = 0;
            for (var i = 0; i < plain.Length; i++)
            {
                if (red[i] == plain[i]) continue;
                if (partial[i] == red[i]) coloredInk++;
                else if (partial[i] == plain[i]) originalInk++;
                else Assert.Fail($"The compositor blended foregrounds at pixel {i}.");
            }
            Assert.True(originalInk > 0 && coloredInk > 0);

            int[] Frame()
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                using var frame = window.CaptureRenderedFrame()!;
                return ReadPixels(frame);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("A👍🏽B", 3, 5, 16, 24)]
    [InlineData("A👩‍💻B", 3, 4, 16, 24)]
    [InlineData("A👍🏽B", 3, 5, 13, 18)]
    [InlineData("A👩‍💻B", 3, 4, 13, 18)]
    [InlineData("A👍🏽B", 3, 5, 12, 16)]
    [InlineData("A👩‍💻B", 3, 4, 12, 16)]
    public void OpaqueForegroundKeepsFallbackInkThatHasItsOwnColor(string text, int start, int end,
        int fontSize, int lineHeight)
    {
        var field = new StateTextField
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = fontSize,
            LineHeight = lineHeight,
            EditingState = new(text)
        };
        var window = DialogTests.Show(field);
        try
        {
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var plain = DrawPixels(presenter, 4);
            field.OutputTransformation = b => b.AddStyle(new() { Foreground = Colors.Red }, 1, b.Length - 1);
            var full = DrawPixels(presenter, 4);
            field.OutputTransformation = b => b.AddStyle(new() { Foreground = Colors.Red }, start, end);
            var partial = DrawPixels(presenter, 4);
            Assert.Contains(plain, pixel => pixel != 0);
            // Color-font ink invariant under a full foreground change also survives a partial
            // change. This uses the actual fallback on the current platform.
            for (var i = 0; i < plain.Length; i++)
                if (plain[i] == full[i] && plain[i] != partial[i])
                    Assert.Fail($"A foreground-independent pixel changed at {i}: {plain[i]:X8} → {partial[i]:X8}.");
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(13, 18)]
    [InlineData(12, 16)]
    public void InteriorSpaceStillAllowsPartialForegroundWhenTheRunFits(int fontSize, int lineHeight)
    {
        var field = new StateTextField
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = fontSize, LineHeight = lineHeight, Foreground = Brushes.Black,
            EditingState = new("e\u0301 B")
        };
        var window = DialogTests.Show(field);
        try
        {
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var red = Color.FromArgb(128, 255, 0, 0);
            var plain = DrawPixels(presenter, 4);
            field.OutputTransformation = b => b.AddStyle(new() { Foreground = red }, 0, 2);
            var full = DrawPixels(presenter, 4);
            field.OutputTransformation = b => b.AddStyle(new() { Foreground = red }, 1, 2);
            var partial = DrawPixels(presenter, 4);
            var originalInk = false;
            var coloredInk = false;
            for (var i = 0; i < plain.Length; i++)
            {
                if (plain[i] == full[i]) continue;
                if (partial[i] == plain[i]) originalInk = true;
                else if (partial[i] == full[i]) coloredInk = true;
                else Assert.Fail($"Clipped or blended glyph ink at pixel {i}.");
            }
            Assert.True(originalInk && coloredInk);
        }
        finally { window.Close(); }
    }

    internal static int[] DrawPixels(SecureTextPresenter presenter, int scale = 1)
    {
        var size = new PixelSize(72 * scale, 64 * scale);
        using var bitmap = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
        var layout = presenter.TextLayout;
        using (var context = bitmap.CreateDrawingContext())
            layout.Draw(context, new Point(4 - layout.TextLines[0].Start, 3));
        return ReadPixels(bitmap);
    }

    private static int[] ReadPixels(Bitmap bitmap)
    {
        var size = bitmap.PixelSize;
        using var copy = new WriteableBitmap(size, bitmap.Dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var pixels = copy.Lock();
        bitmap.CopyPixels(pixels);
        var values = new int[size.Width * size.Height];
        for (var y = 0; y < size.Height; y++)
            Marshal.Copy(pixels.Address + y * pixels.RowBytes, values, y * size.Width, size.Width);
        return values;
    }
}
