using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Material3Expressive.Components;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Typography;
using Xunit;

namespace Material3Expressive.Tests;

public class TextBaselineIntegrationTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SupportingContentReclassifiesBothListRowsUsingAllPlacedLines(bool legacy)
    {
        using var clock = new MotionTestClockScope();
        var first = new Border { Width = 30, Height = 8 };
        var second = new Border { Width = 30, Height = 8 };
        MaterialTextBaseline.SetFirst(first, 4);
        MaterialTextBaseline.SetFirst(second, 4);
        var panel = new StackPanel { Spacing = 4, Children = { first, second } };
        var title = new Border { Width = 60, Height = 20 };
        Control row = legacy
            ? new LegacyListItem { Width = 240, Content = title, SupportingContent = panel }
            : new ListItem { Width = 240, Content = title, SupportingContent = panel };
        var window = DialogTests.Show(row);
        try
        {
            Check(88);
            second.IsVisible = false;
            Check(72);
            second.IsVisible = true;
            Check(88);
            MaterialTextBaseline.SetFirst(panel, 5);
            Check(72);
            MaterialTextBaseline.SetLast(panel, 17);
            Check(88);
        }
        finally { window.Close(); }

        void Check(double height)
        {
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal(height, row.Bounds.Height);
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActionBaselineFollowsRegisteredPresenterInDefaultAndCustomTemplates(bool custom)
    {
        using var clock = new MotionTestClockScope();
        var marker = new Border { Width = 35, Height = 16 };
        MaterialTextBaseline.SetFirst(marker, 10);
        var action = new Button
        {
            Content = marker, Padding = new Thickness(8, 3, 8, 6),
            Margin = new Thickness(0, 3, 0, 0), MinHeight = 50
        };
        var message = new Border { Width = 45, Height = 20 };
        MaterialTextBaseline.SetFirst(message, 12);
        var host = new Snackbar { Content = message, Action = action };
        if (custom)
            action.Template = new FuncControlTemplate<Button>((owner, names) => new Grid
            {
                Children =
                {
                    new TextBlock { Text = "Decoration" },
                    new ContentPresenter
                    {
                        Name = "PART_ContentPresenter", Content = owner.Content, Margin = new Thickness(0, 7, 0, 0),
                        VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Bottom
                    }.RegisterInNameScope(names)
                }
            });
        var window = DialogTests.Show(host, fluent: true);
        try
        {
            Check();
            action.VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top;
            action.Padding = new Thickness(10, 13, 10, 2);
            Check();
            MaterialTextBaseline.SetLast(action, 32);
            Check(32);
            MaterialTextBaseline.SetLast(action, null);
            MaterialTextBaseline.SetFirst(marker, 7);
            Check();
        }
        finally { window.Close(); }

        void Check(int? last = null)
        {
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var offset = MaterialTextBaseline.GetFirst(marker)!.Value;
            var first = marker.TranslatePoint(default, action)!.Value.Y + offset;
            var pair = MaterialTextBaseline.Read(action, 1);
            Assert.Equal(first + action.Margin.Top, pair.First);
            Assert.Equal((last ?? first) + action.Margin.Top, pair.Last);
            Assert.Equal(message.TranslatePoint(default, host)!.Value.Y + 12, marker.TranslatePoint(default, host)!.Value.Y + offset);
        }
    }

    private sealed class MessagePanel : Panel
    {
        public double CaptionY { get; set; } = 4;
        public int Arrangements { get; private set; }

        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (var child in Children) child.Measure(availableSize);
            return new Size(96, 40);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            Arrangements++;
            Children[0].Arrange(new Rect(2, 22, 60, 14));
            Children[1].Arrange(new Rect(2, CaptionY, 60, 14));
            return finalSize;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlacedChildrenMergeBaselinesAndFollowPositionOnlyChanges(bool tooltip)
    {
        using var clock = new MotionTestClockScope();
        var end = new Border();
        var caption = new Border();
        MaterialTextBaseline.SetFirst(end, 6);
        MaterialTextBaseline.SetLast(end, 10);
        MaterialTextBaseline.SetFirst(caption, 8);
        var panel = new MessagePanel { Children = { end, caption } };
        var outer = new Border { Child = panel, Padding = new Thickness(3), BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 2, 0, 0) };
        Control host = tooltip
            ? new RichTooltip { Title = outer, Content = new Border { Width = 40, Height = 8 } }
            : new Snackbar { Content = outer, Action = new Border { Width = 24, Height = 24 }, ActionOnNewLine = true };
        var window = DialogTests.Show(host);
        try
        {
            Check(18, 38);
            panel.CaptionY = 8;
            panel.InvalidateArrange();
            Check(22, 38);
            end.IsVisible = false;
            Check(22, 22);
            MaterialTextBaseline.SetLast(outer, 26);
            Check(22, 28);
            MaterialTextBaseline.SetFirst(outer, 5);
            Check(7, 28);
            panel.CaptionY = 1;
            panel.InvalidateArrange();
            Check(7, 28);
            MaterialTextBaseline.SetFirst(outer, null);
            MaterialTextBaseline.SetLast(outer, null);
            Check(15, 15);
            window.Content = null;
            panel.CaptionY = 5;
            panel.InvalidateArrange();
            window.Content = host;
            Check(19, 19);
            var count = panel.Arrangements;
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(count, panel.Arrangements);
        }
        finally { window.Close(); }

        void Check(int first, int last)
        {
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal((first, last), MaterialTextBaseline.Read(outer, 1));
            Assert.Equal(tooltip ? 28 : 30, outer.TranslatePoint(default, host)!.Value.Y - outer.Margin.Top + first);
        }
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(2)]
    public void NestedNativeTextUsesItsActualPlacementBeforeAndAfterWrapping(double density)
    {
        using var clock = new MotionTestClockScope();
        var text = new TextBlock { Text = "Short", FontSize = 12, Padding = new Thickness(2),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        var panel = new Grid { Width = 124, Height = 54, Children = { new Border { Width = 8 }, text } };
        var wrapper = new Border { Child = panel, Padding = new Thickness(0, 3.5, 0, 2) };
        var host = new Snackbar { Content = wrapper };
        var window = DialogTests.Show(host);
        try
        {
            window.SetRenderScaling(density);
            Check();
            Assert.Single(text.TextLayout.TextLines);
            text.Text = "Longer title that wraps to a second line";
            Check();
            Assert.True(text.TextLayout.TextLines.Count > 1);
        }
        finally { window.Close(); }

        void Check()
        {
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var top = text.TranslatePoint(default, wrapper)!.Value.Y + text.Padding.Top;
            var lines = text.TextLayout.TextLines;
            var first = MathUtils.DipToPx(top + lines[0].Baseline, density);
            var last = MathUtils.DipToPx(top + lines.Take(lines.Count - 1).Sum(line => line.Height) + lines[^1].Baseline, density);
            Assert.Equal((first, last), MaterialTextBaseline.Read(wrapper, density));
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BadgedBoxNativeTextAndTemplateReplacementKeepMeasuredBaselineOffsets(bool nested)
    {
        using var clock = new MotionTestClockScope();
        var text = new TextBlock { Text = "First\nLast", Margin = new Thickness(0, 3, 0, 1) };
        var inner = new BadgedBox { Content = text, Badge = new Badge { Content = "999" } };
        var box = nested ? new BadgedBox { Content = inner, Badge = new Badge() } : inner;
        box.Height = 80;
        box.Margin = new Thickness(0, 4, 0, 2);
        var window = DialogTests.Show(box);
        try
        {
            void AssertActualLines()
            {
                var pair = MaterialTextBaseline.Read(box, 1);
                var origin = box.Margin.Top + text.TranslatePoint(default, box)!.Value.Y;
                var lines = text.TextLayout.TextLines;
                Assert.Equal(MathUtils.DipToPx(origin + lines[0].Baseline, 1), pair.First);
                Assert.Equal(MathUtils.DipToPx(origin + lines.Take(lines.Count - 1).Sum(l => l.Height) + lines[^1].Baseline, 1), pair.Last);
            }
            AssertActualLines();
            box.Height = 96; window.UpdateLayout(); AssertActualLines();
            MaterialTextBaseline.SetLast(box, 70); window.UpdateLayout();
            Assert.Equal(74, MaterialTextBaseline.Read(box, 1).Last);
            box.ClearValue(MaterialTextBaseline.LastProperty); window.UpdateLayout(); AssertActualLines();
            inner.Content = null;
            inner.ContentTemplate = new FuncDataTemplate<object>((_, _) => text = new TextBlock { Text = "Template\nContent" });
            window.UpdateLayout(); AssertActualLines();
            var template = box.Template;
            box.Template = null; window.UpdateLayout();
            Assert.Equal((int.MinValue, int.MinValue), MaterialTextBaseline.Read(box, 1));
            box.Template = template; window.UpdateLayout(); AssertActualLines();
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1, false, true)]
    [InlineData(1.25, false, true)]
    [InlineData(1.5, false, true)]
    [InlineData(1.5, true, true)]
    [InlineData(1.5, true, false)]
    [InlineData(2, true, true)]
    [InlineData(4, false, true)]
    public void BadgedBoxPublishesPlacedTextBaselinesDuringMeasure(double density, bool nested, bool roundLayout)
    {
        using var clock = new MotionTestClockScope();
        var text = new TextBlock { Text = "First\nLast", FontSize = 11, Margin = new Thickness(0, 3, 0, 1) };
        var inner = new BadgedBox { Content = text, Badge = new Badge() };
        var box = nested ? new BadgedBox { Content = inner, Badge = new Badge() } : inner;
        if (nested) inner.Margin = new Thickness(0, 1.5, 0, .5);
        box.UseLayoutRounding = roundLayout;
        box.Margin = new Thickness(0, 4, 0, 2);
        box.Height = 79;
        var host = new MeasureBaselineProbe(box, text, density) { Child = box };
        var window = DialogTests.Show(new Border());
        try
        {
            window.SetRenderScaling(density);
            window.Content = host;
            foreach (var height in new[] { 79, 80, 81, 82 })
            {
                box.Height = height;
                window.UpdateLayout();
                var origin = box.Margin.Top + text.TranslatePoint(default, box)!.Value.Y;
                var lines = text.TextLayout.TextLines;
                var expected = (
                    MathUtils.DipToPx(origin + lines[0].Baseline, density),
                    MathUtils.DipToPx(origin + lines.Take(lines.Count - 1).Sum(l => l.Height) + lines[^1].Baseline, density));
                Assert.Equal(expected, host.Measured);
                Assert.Equal(expected, MaterialTextBaseline.Read(box, density));
            }
            Assert.True(host.ReadBeforeFirstArrange);
        }
        finally { window.Close(); }
    }

    private sealed class MeasureBaselineProbe(BadgedBox box, TextBlock text, double density) : Decorator
    {
        public (int First, int Last) Measured { get; private set; }
        public bool ReadBeforeFirstArrange { get; private set; }

        protected override Size MeasureOverride(Size availableSize)
        {
            var size = base.MeasureOverride(availableSize);
            var arranged = text.IsArrangeValid;
            Measured = MaterialTextBaseline.Read(box, density);
            Assert.Equal(arranged, text.IsArrangeValid);
            ReadBeforeFirstArrange |= !arranged;
            return size;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BadgedBoxForwardsOnlyAnchorBaselinesAndInvalidatesConsumers(bool tooltipHost)
    {
        using var clock = new MotionTestClockScope();
        var anchor = new Border { Width = 60, Height = 32 };
        MaterialTextBaseline.SetFirst(anchor, 10);
        MaterialTextBaseline.SetLast(anchor, 26);
        var badgeContent = new Border { Width = 8, Height = 16 };
        MaterialTextBaseline.SetFirst(badgeContent, 1);
        MaterialTextBaseline.SetLast(badgeContent, 15);
        var box = new BadgedBox { Content = anchor, Badge = new Badge { Content = badgeContent } };
        Control host = tooltipHost ? new RichTooltip { Title = box, Content = new Border { Width = 40, Height = 8 } }
            : new Snackbar { Content = box, Action = new Border { Width = 24, Height = 24 }, ActionOnNewLine = true };
        var window = DialogTests.Show(host);
        try
        {
            void AssertBaseline(double first, double last)
            {
                Assert.Equal((first, last), (MaterialTextBaseline.Read(box, 1).First, MaterialTextBaseline.Read(box, 1).Last));
                Assert.Equal(tooltipHost ? 28 : 30, anchor.TranslatePoint(default, host)!.Value.Y + first);
            }
            AssertBaseline(10, 26);
            MaterialTextBaseline.SetFirst(anchor, 6); Flush(); AssertBaseline(6, 26);
            MaterialTextBaseline.SetLast(anchor, 20); Flush(); AssertBaseline(6, 20);
            MaterialTextBaseline.SetFirst(badgeContent, 30); Flush(); AssertBaseline(6, 20);
            MaterialTextBaseline.SetFirst(box, 12); Flush();
            Assert.Equal((12, 12), MaterialTextBaseline.Read(box, 1));
            box.ClearValue(MaterialTextBaseline.FirstProperty); Flush(); AssertBaseline(6, 20);
            box.Content = new Border { Width = 60, Height = 32 }; Flush();
            Assert.Equal((int.MinValue, int.MinValue), MaterialTextBaseline.Read(box, 1));
            box.Content = anchor; Flush(); AssertBaseline(6, 20);
            window.Content = null; window.Content = host; Flush(); AssertBaseline(6, 20);
        }
        finally { window.Close(); }
        void Flush() { window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(3)]
    public void Snackbar_LastOnlyOnWrapperPreservesAutomaticFirstBaseline(double marginTop)
    {
        using var clock = new MotionTestClockScope();
        var text = new TextBlock { Text = "First\nLast" };
        var content = new Grid { Margin = new Thickness(0, marginTop, 0, 0), Children = { text } };
        var snackbar = new Snackbar { Content = content, Action = new Border { Width = 24, Height = 24 } };
        var window = DialogTests.Show(snackbar);
        try
        {
            var height = snackbar.Bounds.Height;
            var top = text.TranslatePoint(default, snackbar)!.Value.Y;
            var lines = text.TextLayout.TextLines;
            var last = lines.Take(lines.Count - 1).Sum(line => line.Height) + lines[^1].Baseline;
            MaterialTextBaseline.SetLast(content, last);
            window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(height, snackbar.Bounds.Height);
            Assert.Equal(top, text.TranslatePoint(default, snackbar)!.Value.Y);
            Assert.Equal(30, top + MathUtils.DipToPx((float)lines[0].Baseline, 1));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Snackbar_CustomBaselinesUpdateWithoutSizeChanges(bool newLine)
    {
        using var clock = new MotionTestClockScope();
        var content = new Border { Width = 80, Height = 40 };
        var action = new Border { Width = 40, Height = 24 };
        MaterialTextBaseline.SetFirst(content, 10);
        MaterialTextBaseline.SetLast(content, 30);
        MaterialTextBaseline.SetFirst(action, 16);
        var snackbar = new Snackbar { Content = content, Action = action, ActionOnNewLine = newLine };
        var window = DialogTests.Show(snackbar);
        try
        {
            Assert.Equal(30, content.TranslatePoint(default, snackbar)!.Value.Y + 10);
            if (newLine) Assert.Equal(62, action.TranslatePoint(default, snackbar)!.Value.Y);
            else Assert.Equal(68, snackbar.Bounds.Height);
            MaterialTextBaseline.SetFirst(content, 14);
            Flush();
            Assert.Equal(30, content.TranslatePoint(default, snackbar)!.Value.Y + 14);
            if (newLine) Assert.Equal(58, action.TranslatePoint(default, snackbar)!.Value.Y);
            MaterialTextBaseline.SetLast(content, 14);
            Flush();
            if (!newLine)
            {
                Assert.Equal(48, snackbar.Bounds.Height);
                Assert.Equal(content.TranslatePoint(default, snackbar)!.Value.Y + 14,
                    action.TranslatePoint(default, snackbar)!.Value.Y + 16);
            }
            window.Content = null; window.Content = snackbar; Flush();
            Assert.Equal(new Size(80, 40), content.Bounds.Size);
        }
        finally { window.Close(); }
        void Flush() { window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
    }

    [AvaloniaFact]
    public void RichTooltip_ExplicitBaselineOverridesNativeAndClearsBackToIt()
    {
        using var clock = new MotionTestClockScope();
        var title = new Border { Width = 40, Height = 20, Margin = new Thickness(0, 3, 0, 0) };
        TextBlock.SetBaselineOffset(title, 8);
        MaterialTextBaseline.SetFirst(title, 12);
        var tooltip = new RichTooltip { Title = new ContentPresenter { Content = title, Padding = new Thickness(0, 2, 0, 0) }, Content = "Text" };
        var window = DialogTests.Show(tooltip);
        try
        {
            Assert.Equal(28, title.TranslatePoint(default, tooltip)!.Value.Y + 12);
            MaterialTextBaseline.SetFirst(title, 6); Flush();
            Assert.Equal(28, title.TranslatePoint(default, tooltip)!.Value.Y + 6);
            title.ClearValue(MaterialTextBaseline.FirstProperty); Flush();
            Assert.Equal(28, title.TranslatePoint(default, tooltip)!.Value.Y + 8);
        }
        finally { window.Close(); }
        void Flush() { window.UpdateLayout(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
    }

    [AvaloniaFact]
    public void AttachedBaselinesSupportXamlAndBindingsWithoutInheritingIntoChildren()
    {
        var root = (Border)AvaloniaXamlLoader.Load(new Uri("avares://Material3Expressive.Tests/Fixtures/TextBaseline.axaml"));
        Assert.Equal(12.25, MaterialTextBaseline.GetFirst(root));
        Assert.Equal(32.25, MaterialTextBaseline.GetLast(root));
        Assert.Null(MaterialTextBaseline.GetFirst(root.Child!));
        var target = new Border();
        using var binding = target.Bind(MaterialTextBaseline.FirstProperty, root.GetObservable(MaterialTextBaseline.FirstProperty));
        MaterialTextBaseline.SetFirst(root, -2);
        Assert.Equal(-2, MaterialTextBaseline.GetFirst(target));
        Assert.Throws<ArgumentException>(() => { MaterialTextBaseline.SetFirst(root, double.NaN); });
    }
}
