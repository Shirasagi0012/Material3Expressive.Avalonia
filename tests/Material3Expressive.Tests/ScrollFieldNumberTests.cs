using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Foundation.Typography;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class ScrollFieldNumberTests
{
    [AvaloniaTheory]
    [InlineData(false, 1)]
    [InlineData(false, 1.25)]
    [InlineData(false, 1.3)]
    [InlineData(false, 4)]
    [InlineData(true, 1)]
    [InlineData(true, 1.5)]
    [InlineData(true, 4)]
    public void RobotoCentersTheRequestedLineHeightInPhysicalPixels(bool selected, double scale)
    {
        using var clock = new MotionTestClockScope();
        var number = new ScrollFieldNumber { Index = 7, IsSelected = selected };
        var window = Show(number, scale, "en-US");
        try
        {
            Assert.Equal("07", number.Text);
            var face = new Typeface(number.FontFamily, number.FontStyle, number.FontWeight, number.FontStretch);
            var metrics = SkiaTypefaceMetrics.For(face.GlyphTypeface);
            var center = (number.LineHeight + number.FontSize * (metrics.Ascent - metrics.Descent)) / 2;
            var baselinePx = number.NumberBaseline!.Value * scale;
            // Half-pixel baseline rounding plus at most a quarter pixel from centering
            // the empty line after its intrinsic height was rounded.
            Assert.Equal(Math.Round(baselinePx), baselinePx, 6);
            Assert.InRange(Math.Abs(baselinePx - center * scale), 0, .75);
            Assert.Equal(Math.Round(number.LineHeight * scale), number.Bounds.Height * scale, 5);
            Assert.Equal(selected ? FontWeight.Medium : FontWeight.Normal, number.FontWeight);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("ar-EG", "٠٧")]
    [InlineData("fa-IR", "۰۷")]
    public void LocalizedDigitsRetainTheActualFallbackAndPrimaryLineExtents(string locale, string digits)
    {
        using var clock = new MotionTestClockScope();
        var number = new ScrollFieldNumber { Index = 7 };
        var window = Show(number, 4, locale);
        try
        {
            Assert.Equal(digits, number.Text);
            var run = Assert.Single(number.TextLayout.TextLines.Single().TextRuns.OfType<ShapedTextRun>());
            var primary = new Typeface(number.FontFamily).GlyphTypeface;
            var fallback = run.ShapedBuffer.GlyphTypeface;
            var metrics = SkiaTypefaceMetrics.For(fallback);
            var main = SkiaTypefaceMetrics.For(primary);
            // Some system fallback faces do not expose their font stream or have
            // variable metrics. In that case the platform layout remains authoritative.
            if (metrics.Ascent <= 0 || main.Ascent <= 0)
            {
                Assert.Null(number.NumberBaseline);
                Assert.Equal(number.TextLayout.Height, number.Bounds.Height, 5);
                return;
            }
            // The fallback depends on the platform. Each centered run contributes its
            // own ascent and descent, so a taller ascent can add to the line's height.
            double Ascent(SkiaTypefaceMetrics face) =>
                (number.LineHeight + number.FontSize * (face.Ascent - face.Descent)) / 2;
            var top = Math.Max(Ascent(main), Ascent(metrics));
            var bottom = number.LineHeight - Math.Min(Ascent(main), Ascent(metrics));
            Assert.InRange(Math.Abs(number.NumberBaseline!.Value - top), 0, .25);
            Assert.InRange(Math.Abs(number.Bounds.Height - (top + bottom)), 0, .25);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1, false)]
    [InlineData(1.25, true)]
    [InlineData(2.5, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    public void ReversingClearsEveryPreviousGlyphPixelWithoutExpandingHitArea(double scale, bool compact)
    {
        using var clock = new MotionTestClockScope();
        var number = new ScrollFieldNumber { Index = 7, SelectedContentColor = Colors.Black,
            UnselectedContentColor = Colors.Blue };
        if (compact)
            number.Resources.MergedDictionaries.Add(new MaterialResource { Children = { new CompactDensityTokenSource() } });
        var window = Show(number, scale, "en-US");
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var initial = Frame();
            var baseline = number.NumberBaseline!.Value;
            Assert.Equal(Math.Round(baseline * scale), baseline * scale, 6);
            if (compact) Assert.Equal(53, number.Bounds.Height * scale, 5);
            Assert.NotSame(number, window.InputHitTest(number.TranslatePoint(new Point(.5, .5), window)!.Value));
            number.IsSelected = true;
            for (var ms = 16; ms <= 640; ms += 16)
            {
                if (ms == 80) number.IsSelected = false;
                clock.SendFrame(TimeSpan.FromMilliseconds(ms));
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
            }
            Assert.Equal(compact ? 34 : 45, number.FontSize);
            Assert.Equal(baseline, number.NumberBaseline);
            Assert.Equal(Colors.Blue, ((ISolidColorBrush)number.Foreground!).Color);
            Assert.Equal(initial, Frame());
        }
        finally { window.Close(); }

        byte[] Frame()
        {
            using var bitmap = window.CaptureRenderedFrame()!;
            using var stream = new MemoryStream();
            bitmap.Save(stream, PngBitmapEncoderOptions.Default);
            return stream.ToArray();
        }
    }

    [AvaloniaFact]
    public void CustomTypographyAndMultilineContentKeepNativeTextLayout()
    {
        using var clock = new MotionTestClockScope();
        var number = new ScrollFieldNumber { Index = 7, LineHeight = 70 };
        var window = Show(number, 1, "en-US");
        try
        {
            Assert.Null(number.NumberBaseline);
            Assert.Equal(70, number.Bounds.Height);
            number.ClearValue(TextBlock.LineHeightProperty);
            window.UpdateLayout();
            Assert.NotNull(number.NumberBaseline);
            number.Text = "07\n08";
            window.UpdateLayout();
            Assert.Null(number.NumberBaseline);
            Assert.Equal(2, number.TextLayout.TextLines.Count);
            Assert.Equal(number.TextLayout.Height, number.Bounds.Height);
        }
        finally { window.Close(); }
    }

    private static MotionTestWindow Show(ScrollFieldNumber number, double scale, string locale)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(locale);
            var window = new MotionTestWindow { Width = 200, Height = 120, Background = Brushes.White };
            window.Styles.Add(new MaterialTheme());
            window.Resources[MaterialTokens.Ref.Typeface.Brand] =
                new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto");
            number.HorizontalAlignment = HorizontalAlignment.Center;
            number.VerticalAlignment = VerticalAlignment.Center;
            window.Content = new Grid { Children = { number } };
            window.SetRenderScaling(scale);
            window.Show();
            window.UpdateLayout();
            return window;
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }
}
