using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Material3Expressive.Components;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public class TextLinkTests
{
    private static (Window Window, TextLinkHost Host, TextBlock Text, TextLink Link) Mount()
    {
        var link = new TextLink { NavigateUri = new Uri("https://example.invalid") };
        link.Inlines.Add(new Run("read"));
        link.Inlines.Add(new LineBreak());
        link.Inlines.Add(new Bold { Inlines = { new Run("more") } });
        var text = new MaterialTextBlock { FontSize = 16, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(4) };
        text.Inlines!.Add(new Run("Intro: "));
        text.Inlines.Add(link);
        text.Inlines.Add(new Run(" after."));
        var host = new TextLinkHost { Width = 180, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top, Content = text };
        var window = new MotionTestWindow { Width = 240, Height = 120 };
        window.Styles.Add(new MaterialTheme());
        window.Content = new Grid { Children = { host } };
        window.Show();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame();
        return (window, host, text, link);
    }

    [AvaloniaFact]
    public void MultilineLinkHasOneTargetAndOnlyItsTextActivatesIt()
    {
        var (window, host, text, link) = Mount();
        try
        {
            var target = Assert.Single(host.GetVisualChildren().OfType<Button>());
            var peer = ControlAutomationPeer.CreatePeerForElement(target)!;
            Assert.Equal(AutomationControlType.Hyperlink, peer.GetAutomationControlType());
            Assert.Equal("read" + Environment.NewLine + "more", peer.GetName());
            var clicked = 0;
            link.Click += (sender, _) => { Assert.Same(link, sender); clicked++; };
            var boxes = text.TextLayout.HitTestTextRange(7, 4 + Environment.NewLine.Length + 4)
                .Where(r => r.Width > 0).ToArray();
            Assert.Equal(2, boxes.Length);
            var first = text.TranslatePoint(boxes[0].Center + new Vector(4, 4), window)!.Value;
            var second = text.TranslatePoint(boxes[1].Center + new Vector(4, 4), window)!.Value;
            var gap = new Point(second.X, first.Y);
            Assert.NotSame(target, window.InputHitTest(gap));
            Assert.Same(target, window.InputHitTest(first));
            Assert.Same(target, window.InputHitTest(second));
            window.MouseMove(first);
            window.MouseDown(first, MouseButton.Left);
            Assert.Contains(":pressed", link.Classes);
            window.MouseUp(gap, MouseButton.Left);
            Assert.Equal(0, clicked);
            window.MouseMove(second);
            window.MouseDown(second, MouseButton.Left);
            window.MouseUp(second, MouseButton.Left);
            Assert.Equal(1, clicked);
            ((IInvokeProvider)peer).Invoke();
            Assert.Equal(2, clicked);
            Assert.Contains(TextDecorations.Underline[0], link.TextDecorations!);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitLinkThemeCommitsFirstStyleOnFollowingFrameAndDropsItOnRemoval()
    {
        using var clock = new MotionTestClockScope();
        var (window, host, text, link) = Mount();
        var theme = new ControlTheme(typeof(TextLink));
        theme.Setters.Add(new Setter(TextLink.ForegroundProperty, Brushes.Blue));
        var focused = new Style(s => s.Nesting().Class(":focus"));
        focused.Setters.Add(new Setter(TextLink.ForegroundProperty, Brushes.Green));
        theme.Add(focused);
        try
        {
            var original = link.Foreground;
            link.Theme = theme;
            window.UpdateLayout();
            Assert.Same(Brushes.Blue, link.Foreground);
            var target = Assert.Single(host.GetVisualChildren().OfType<Button>());
            Assert.True(target.Focus(NavigationMethod.Tab));
            Assert.True(target.IsFocused);
            Assert.True(clock.PendingFrameCount > 0);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Same(Brushes.Blue, link.Foreground);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Same(Brushes.Green, link.Foreground);
            link.ClearValue(StyledElement.ThemeProperty);
            window.UpdateLayout();
            Assert.Equal(original, link.Foreground);

            text.Inlines!.Clear();
            var next = new TextLink { Theme = theme, Inlines = { new Run("next") } };
            text.Inlines.Add(next);
            window.UpdateLayout();
            target = Assert.Single(host.GetVisualChildren().OfType<Button>());
            Assert.True(target.Focus(NavigationMethod.Tab));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            host.Content = null;
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.DoesNotContain(":focus", next.Classes);
            Assert.DoesNotContain(":focus", link.Classes);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void LinkActivationTracksBothKeysAndPointerClicksLeaveTabOrderIntact()
    {
        var (window, host, text, link) = Mount();
        try
        {
            var target = Assert.Single(host.GetVisualChildren().OfType<Button>());
            var clickPoint = text.TranslatePoint(text.TextLayout.HitTestTextRange(7, 4).First().Center + new Vector(4, 4), window)!.Value;
            var clicks = 0;
            link.Click += (_, _) => clicks++;
            window.MouseDown(clickPoint, MouseButton.Left);
            window.MouseUp(clickPoint, MouseButton.Left);
            Assert.Equal(1, clicks);
            Assert.False(target.IsFocused);
            KeyDown(Key.Tab);
            KeyUp(Key.Tab);
            Assert.True(target.IsFocused);
            KeyDown(Key.Enter);
            KeyDown(Key.Space);
            KeyUp(Key.Enter);
            KeyUp(Key.Enter);
            Assert.Contains(":pressed", link.Classes);
            Assert.Equal(2, clicks);
            KeyUp(Key.Space);
            Assert.DoesNotContain(":pressed", link.Classes);
            Assert.Equal(3, clicks);
        }
        finally { window.Close(); }

        void KeyDown(Key key) => window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        void KeyUp(Key key) => window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Space)]
    public void FocusSurvivesReflowAndKeyOnlyActivatesOnMatchingRelease(Key key)
    {
        var (window, host, text, link) = Mount();
        try
        {
            var target = Assert.Single(host.GetVisualChildren().OfType<Button>());
            var clicks = 0;
            link.Click += (_, _) => clicks++;
            target.Focus(NavigationMethod.Tab);
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            Assert.Equal(0, clicks);
            Assert.Contains(":pressed", link.Classes);
            host.Width = 82;
            window.UpdateLayout();
            Assert.Same(target, Assert.Single(host.GetVisualChildren().OfType<Button>()));
            Assert.True(target.IsFocused);
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Assert.Equal(1, clicks);
            Assert.DoesNotContain(":pressed", link.Classes);
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            host.IsEnabled = false;
            host.IsEnabled = true;
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Assert.Equal(1, clicks);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(150, 1, "Start read", false)]
    [InlineData(50, 1, "Start …", false)]
    [InlineData(50, 3, "more…", true)]
    public void EllipsisUsesParagraphWidthAndTheLastVisibleSpan(int width, int lines, string lastText, bool onLink)
    {
        // Fixed Desktop Text(AnnotatedString), text-link.ellipsis and text-link.pointer/narrow.
        var text = new MaterialTextBlock
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 16, LetterSpacing = 0, Foreground = Brushes.Black,
            TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = lines
        };
        var link = new TextLink { Foreground = Brushes.Red, Inlines = { new Run("read\nmore") } };
        text.Inlines!.Add(new Run("Start "));
        text.Inlines.Add(link);
        text.Inlines.Add(new Run(" and help"));
        var host = new TextLinkHost { Width = width, Content = text, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top };
        var window = DialogTests.Show(host, 90, width: 180);
        try
        {
            window.SetRenderScaling(4);
            window.UpdateLayout();
            var line = text.TextLayout.TextLines[^1];
            var shown = string.Concat(line.TextRuns.Select(r => r.Text.ToString())).TrimEnd('\r', '\n');
            Assert.Equal(lastText, shown);
            Assert.Equal(lastText.EndsWith('…'), line.HasCollapsed);
            Assert.InRange(line.WidthIncludingTrailingWhitespace, 0, width);
            if (line.HasCollapsed)
            {
                var brush = Assert.IsAssignableFrom<ISolidColorBrush>(line.TextRuns[^1].Properties!.ForegroundBrush);
                Assert.Equal(onLink ? Colors.Red : Colors.Black, brush.Color);
            }
            var targets = host.GetVisualChildren().OfType<Button>().ToList();
            if (lastText == "Start …") Assert.Empty(targets);
            else
            {
                var target = Assert.Single(targets);
                var y = target.Bounds.Bottom - 6;
                Assert.Same(target, host.InputHitTest(new Point(width == 50 ? 35 : 66, y)));
                Assert.NotSame(target, host.InputHitTest(new Point(width == 50 ? 45 : 75, y)));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MaterialUnderlineCrossesDescendersAndPaintsTheTranslucentLineOnce()
    {
        var text = new MaterialTextBlock
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 16, LetterSpacing = 0, Foreground = Brushes.Black, Background = Brushes.White,
            VerticalAlignment = VerticalAlignment.Top
        };
        var link = new TextLink { Foreground = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0)),
            Inlines = { new Run("help") } };
        text.Inlines!.Add(link);
        double baseline = 0;
        text.TextLayoutChanged += (_, e) => baseline = e.FirstBaseline;
        var window = DialogTests.Show(text, 50, width: 120);
        try
        {
            window.SetRenderScaling(4);
            window.UpdateLayout();
            using var frame = window.CaptureRenderedFrame()!;
            var line = Assert.Single(text.TextLayout.TextLines);
            var run = Assert.Single(line.TextRuns.OfType<Avalonia.Media.TextFormatting.ShapedTextRun>());
            var origin = text.TranslatePoint(default, window)!.Value;
            var left = (int)(origin.X * 4);
            var y = (int)Math.Floor((origin.Y + baseline + run.TextMetrics.UnderlinePosition) * 4);
            var width = (int)(line.Width * 4);
            // SkikoParagraphBuilder explicitly requests gaps=false. A second
            // stroke over the original would darken the clear space before h.
            Assert.InRange(RenderedPixels.PixelAt(frame, left + 1, y).R, 126, 129);
            for (var x = 1; x < width - 1; x++)
                Assert.True(RenderedPixels.PixelAt(frame, left + x, y).R <= 129, $"Underline gap at {x}/{width}");
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RtlEllipsisKeepsTheLeadingStyleAndNeverSplitsACluster()
    {
        const string leading = "אבגדהוזחטיכל";
        var text = new MaterialTextBlock { FontSize = 16, FlowDirection = FlowDirection.RightToLeft,
            TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
        text.Inlines!.Add(new Run(leading) { Foreground = Brushes.Red });
        text.Inlines.Add(new Run("desktop") { Foreground = Brushes.Blue });
        text.Measure(new Size(46, 90));
        var line = Assert.Single(text.TextLayout.TextLines);
        Assert.True(line.HasCollapsed);
        var symbol = Assert.Single(line.TextRuns, run => run.Text.Span.SequenceEqual("…"));
        Assert.Same(Brushes.Red, symbol.Properties!.ForegroundBrush);
        var prefix = string.Concat(line.TextRuns.Except([symbol]).Select(r => r.Text.ToString()));
        Assert.NotEmpty(prefix);
        Assert.StartsWith(prefix, leading);
        Assert.True(line.WidthIncludingTrailingWhitespace <= 46);

        text.Inlines.Clear();
        text.Text = "😀😀😀😀😀";
        text.Measure(new Size(42, 90));
        line = Assert.Single(text.TextLayout.TextLines);
        Assert.True(line.HasCollapsed);
        Assert.All(line.TextRuns, run => Assert.DoesNotContain(run.Text.ToString().EnumerateRunes(),
            rune => rune == System.Text.Rune.ReplacementChar));
        text.Measure(new Size(1, 90));
        Assert.Empty(Assert.Single(text.TextLayout.TextLines).TextRuns);
    }

    [AvaloniaFact]
    public void HiddenAndEmptyRangesLeaveTheTabOrderAndReturnOnWidening()
    {
        var (window, host, text, link) = Mount();
        try
        {
            text.MaxLines = 1;
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            host.Width = 34;
            window.UpdateLayout();
            Assert.Empty(host.GetVisualChildren().OfType<Button>());
            host.Width = 180;
            window.UpdateLayout();
            Assert.Single(host.GetVisualChildren().OfType<Button>());
            link.Inlines.Clear();
            window.UpdateLayout();
            Assert.Empty(host.GetVisualChildren().OfType<Button>());
            host.Content = new TextBlock { Text = "Replacement" };
            window.UpdateLayout();
            Assert.Same(host.Content, Assert.Single(host.GetVisualChildren()));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RightToLeftParagraphHitsItsLinkAfterPaddingAndAlignment()
    {
        var (window, host, text, link) = Mount();
        try
        {
            host.FlowDirection = FlowDirection.RightToLeft;
            text.TextAlignment = TextAlignment.Center;
            text.Inlines!.Clear();
            text.Inlines.Add(new Run("שלום "));
            link.Inlines.Clear();
            link.Inlines.Add(new Run("עולם"));
            text.Inlines.Add(link);
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            using var frame = window.CaptureRenderedFrame();
            var target = Assert.Single(host.GetVisualChildren().OfType<Button>());
            var box = text.TextLayout.HitTestTextRange(5, 4).Single(r => r.Width > 0);
            var point = text.TranslatePoint(box.Center + new Vector(4, 4), window)!.Value;
            Assert.Same(target, window.InputHitTest(point));
            var clicks = 0;
            link.Click += (_, _) => clicks++;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Assert.Equal(1, clicks);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SameSizeParagraphRefreshesTargetsOnInlineReplacement()
    {
        var (window, host, text, link) = Mount();
        try
        {
            var replacement = new TextLink { Inlines = { new Run("new!") } };
            var prefix = new Run("12345 ");
            text.Width = 180;
            text.Height = 56;
            window.UpdateLayout();
            var original = Assert.Single(host.GetVisualChildren().OfType<Button>());
            text.Inlines!.Clear();
            text.Inlines.Add(prefix);
            text.Inlines.Add(replacement);
            window.UpdateLayout();
            var target = Assert.Single(host.GetVisualChildren().OfType<Button>());
            Assert.NotSame(original, target);
            Assert.Equal("new!", AutomationProperties.GetName(target));
        }
        finally { window.Close(); }
    }
}
