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
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Material3Expressive.Components;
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
        var window = new Window { Width = 240, Height = 120 };
        window.Styles.Add((Avalonia.Styling.Styles)AvaloniaXamlLoader.Load(new Uri("avares://Material3Expressive/MaterialTheme.axaml")));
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
