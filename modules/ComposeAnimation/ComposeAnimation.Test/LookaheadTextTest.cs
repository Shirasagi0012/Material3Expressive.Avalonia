using ComposeAnimation.Test.Probes;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class LookaheadTextTest
{
    private const string Paragraph = "The quick brown fox jumps over the lazy dog. The same text wraps differently while the width changes, and the target remains independent.";
    private static T Text<T>() where T : TextBlock, new() => new()
    {
        Text = Paragraph, FontSize = 16, TextWrapping = TextWrapping.Wrap, UseLayoutRounding = false
    };

    private sealed class Fixture : IDisposable
    {
        public ManualFrameSource Frames { get; } = new();
        public LookaheadRoot Root { get; }
        public Window Window { get; }
        public Fixture(Control child)
        {
            Root = new LookaheadRoot { Width = 350, Height = 500, Child = child };
            Window = new AnimationTestWindow(Frames) { Width = 600, Height = 600, Content = Root };
            Window.Show();
            Layout();
        }
        public void Layout() { Dispatcher.UIThread.RunJobs(); Window.UpdateLayout(); }
        public void Step(int ms) { Frames.AdvanceBy(TimeSpan.FromMilliseconds(ms)); Layout(); }
        public void Dispose() { Window.Close(); }
    }

    [Theory]
    [InlineData(TextAlignment.Left, 0)]
    [InlineData(TextAlignment.Center, 7)]
    [InlineData(TextAlignment.Right, -2)]
    public Task IndependentFirstMeasure_MatchesTextBlockWithoutTouchingActualState(TextAlignment alignment, double spacing) => OnUi(() =>
    {
        var text = Text<CountingText>();
        var reference = Text<TextBlock>();
        foreach (var t in new TextBlock[] { text, reference })
        {
            t.TextAlignment = alignment;
            t.Padding = new Thickness(3, 5);
            t.LineSpacing = spacing;
            t.LineHeight = 24;
            t.LetterSpacing = 0.7;
            t.FlowDirection = FlowDirection.RightToLeft;
        }
        var available = new Size(190, double.PositiveInfinity);
        var root = new LookaheadRoot();
        var builder = new LookaheadLayoutBuilder(root.Context);
        var predicted = builder.Measure(text, LayoutConstraints.AtMost(available));
        reference.Measure(available);
        Assert.Equal(reference.DesiredSize.Width, predicted.Width, 5);
        Assert.Equal(reference.DesiredSize.Height, predicted.Height, 5);
        Assert.Equal(0, text.Measures);
        Assert.Equal(0, text.Arrangements);
        Assert.Equal(default, text.DesiredSize);
        Assert.Equal(default, text.Bounds);

        text.Measure(new Size(320, double.PositiveInfinity));
        text.Arrange(new Rect(text.DesiredSize));
        var actual = text.TextLayout;
        var bounds = text.Bounds;
        var measures = text.Measures;
        builder = new LookaheadLayoutBuilder(root.Context);
        Assert.Equal(predicted, builder.Measure(text, LayoutConstraints.AtMost(available)));
        Assert.Same(actual, text.TextLayout);
        Assert.Equal(bounds, text.Bounds);
        Assert.Equal(measures, text.Measures);
    });

    [Fact]
    public Task TextInputs_NotifyRootEvenWhenLeafAlreadyInvalid_AndUnsubscribeOnRemoval() => OnUi(() =>
    {
        var text = Text<LookaheadTextBlock>();
        var stack = new LookaheadStackPanel { Children = { text } };
        using var f = new Fixture(stack);
        var original = f.Root.Snapshot!;
        text.InvalidateMeasure(); // Actual-only leaf invalidation need not invalidate its ancestors.
        Assert.True(stack.IsMeasureValid);
        Assert.True(f.Root.IsMeasureValid);
        text.Text = "New content";
        Assert.Null(f.Root.Snapshot);
        Assert.False(f.Root.IsMeasureValid);
        text.FontSize = 30; // Must still notify while measure-invalid.
        text.Text = Paragraph + Paragraph;
        f.Layout();
        Assert.True(f.Root.Snapshot!.Version > original.Version);
        Assert.True(f.Root.Snapshot.Results[text].MeasuredSize.Height > original.Results[text].MeasuredSize.Height);
        var changed = f.Root.Snapshot;
        text.InvalidateMeasure();
        f.Layout();
        Assert.Same(changed, f.Root.Snapshot);
        text.InvalidateTargetMeasure();
        Assert.Null(f.Root.Snapshot);
        f.Layout();
        Assert.NotSame(changed, f.Root.Snapshot);

        stack.Children.Remove(text);
        f.Layout();
        var removed = f.Root.Snapshot;
        text.InvalidateTargetMeasure();
        Assert.Same(removed, f.Root.Snapshot);
        stack.Children.Add(text);
        f.Layout();
        f.Window.Content = null;
        Assert.Null(f.Root.Snapshot);
        text.Text = "Reattached";
        f.Window.Content = f.Root;
        f.Layout();
        Assert.Equal(text.DesiredSize.Height, f.Root.Snapshot!.Results[text].DesiredSize.Height, 5);
    });

    [Fact]
    public Task AnimatedContentSize_UsesAutoTextTargetAndKeepsTargetWrappingDuringFlight() => OnUi(() =>
    {
        var text = Text<LookaheadTextBlock>();
        text.MaxWidth = 160;
        var animation = new AnimatedContentSize
        {
            Content = text, HorizontalAlignment = HorizontalAlignment.Left,
            AnimationSpec = new TweenSpec<Size>(TimeSpan.FromMilliseconds(100), easing: new LinearEasing())
        };
        var marker = new Border { Width = 20, Height = 10 };
        using var f = new Fixture(new LookaheadStackPanel { Children = { animation, marker } });
        var originalHeight = animation.Bounds.Height;
        text.MaxWidth = 320;
        f.Layout();
        var snapshot = f.Root.Snapshot!;
        var target = snapshot.Results[animation].MeasuredSize;
        var lines = text.TextLayout.TextLines.Count;
        Assert.True(target.Height < originalHeight);
        Assert.Equal(snapshot.Results[animation].DesiredSize.Height, snapshot.Results[marker].Bounds.Y, 5);
        f.Step(16);
        f.Step(50);
        Assert.InRange(animation.Bounds.Height, target.Height + 1, originalHeight - 1);
        Assert.Equal(lines, text.TextLayout.TextLines.Count);
        Assert.Equal(target.Height, text.DesiredSize.Height, 5);
        Assert.Same(snapshot, f.Root.Snapshot);
        text.Text = Paragraph + Paragraph;
        f.Layout();
        var redirected = f.Root.Snapshot!;
        Assert.NotSame(snapshot, redirected);
        f.Step(100);
        Assert.Equal(redirected.Results[animation].DesiredSize.Height, animation.Bounds.Height, 5);
        Assert.Same(redirected, f.Root.Snapshot);
    });

    [Fact]
    public Task WidthApproach_RemeasuresRealText_WithoutChangingTarget_AndRetargets() => OnUi(() =>
    {
        var text = Text<CountingText>();
        var approach = new TextWidthApproach
        {
            Child = text, TargetWidth = 160, HorizontalAlignment = HorizontalAlignment.Left,
            AnimationSpec = new TweenSpec<double>(TimeSpan.FromMilliseconds(100), easing: new LinearEasing())
        };
        var marker = new Border { Width = 20, Height = 10 };
        using var f = new Fixture(new LookaheadStackPanel { Children = { approach, marker } });
        var initialLines = text.TextLayout.TextLines.Count;
        approach.TargetWidth = 320;
        f.Layout();
        var snapshot = f.Root.Snapshot!;
        var targetHeight = snapshot.Results[approach].DesiredSize.Height;
        Assert.Equal(320, snapshot.Results[text].Constraints.MaxWidth);
        Assert.Equal(160, text.Bounds.Width);
        var measures = text.Measures;
        f.Step(16);
        f.Step(50);
        Assert.Equal(240, text.Bounds.Width, 5);
        Assert.True(text.Measures > measures);
        Assert.True(text.TextLayout.TextLines.Count < initialLines);
        Assert.Same(snapshot, f.Root.Snapshot);
        Assert.Equal(targetHeight, snapshot.Results[marker].Bounds.Y, 5);

        approach.TargetWidth = 200;
        f.Layout();
        var redirected = f.Root.Snapshot!;
        Assert.Equal(200, redirected.Results[text].Constraints.MaxWidth);
        Assert.Equal(240, text.Bounds.Width, 5);
        f.Step(50);
        Assert.Equal(220, text.Bounds.Width, 5);
        f.Step(50);
        Assert.Equal(200, text.Bounds.Width, 5);
        Assert.Equal(marker.Bounds.Y, redirected.Results[marker].Bounds.Y, 5);
        Assert.Same(redirected, f.Root.Snapshot);
        approach.TargetWidth = 300;
        f.Layout();
        f.Window.Content = null;
        Assert.Equal(0, f.Frames.PendingFrameCount);
        f.Window.Content = f.Root;
        f.Layout();
        Assert.Equal(300, text.Bounds.Width);
    });

    [Theory]
    [InlineData(false, 120)]
    [InlineData(true, 205)]
    public Task FormattedPredictionMatchesNativeTextWithoutTouchingLiveRuns(bool rtl, int width) => OnUi(() =>
    {
        void Configure(TextBlock block)
        {
            block.UseLayoutRounding = false;
            block.Padding = new Thickness(3, 5, 7, 1);
            block.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            block.TextWrapping = TextWrapping.Wrap;
            block.TextTrimming = TextTrimming.CharacterEllipsis;
            block.LineSpacing = 4;
            block.LetterSpacing = .35;
            block.MaxLines = 4;
            block.Inlines = new InlineCollection
            {
                new Run("Header ") { FontSize = 25 },
                new Span
                {
                    FontSize = 18,
                    Inlines = { new Bold { Inlines = { new Run("nested 中文 Ω") } }, new LineBreak(),
                        new Run("אבג 123 ") { BaselineAlignment = BaselineAlignment.Superscript },
                        new Italic { Inlines = { new Run(Paragraph) } } }
                }
            };
        }
        var reference = new TextBlock();
        var text = new CountingText();
        Configure(reference);
        Configure(text);
        var constraints = new Size(width, double.PositiveInfinity);
        reference.Measure(constraints);
        Assert.True(reference.DesiredSize.Height > 40);
        Assert.Equal(reference.DesiredSize, new LookaheadLayoutBuilder(new LookaheadRoot().Context).Measure(text, LayoutConstraints.AtMost(constraints)));
        Assert.Equal(default, text.DesiredSize);
        Assert.Equal(0, text.Measures);
        text.Measure(new Size(420, 200));
        text.Arrange(new Rect(text.DesiredSize));
        var layout = text.TextLayout;
        var bounds = text.Bounds;
        var measures = text.Measures;
        Assert.Equal(reference.DesiredSize, new LookaheadLayoutBuilder(new LookaheadRoot().Context).Measure(text, LayoutConstraints.AtMost(constraints)));
        Assert.Same(layout, text.TextLayout);
        Assert.Equal(bounds, text.Bounds);
        Assert.Equal(measures, text.Measures);
    });

    [Fact]
    public Task NestedRunChangesInvalidateOnlyTheOwningSnapshot() => OnUi(() =>
    {
        var run = new Run("First");
        var span = new Span { Inlines = { run } };
        var text = new LookaheadTextBlock { Inlines = new InlineCollection { span }, TextWrapping = TextWrapping.Wrap };
        using var f = new Fixture(new LookaheadStackPanel { Children = { text } });
        var original = f.Root.Snapshot!;
        text.InvalidateMeasure();
        run.Text = Paragraph;
        Assert.Null(f.Root.Snapshot);
        f.Layout();
        Assert.True(f.Root.Snapshot!.Results[text].DesiredSize.Height > original.Results[text].DesiredSize.Height);
        var before = text.DesiredSize;
        span.FontSize = 30;
        f.Layout();
        Assert.True(text.DesiredSize.Height > before.Height);
        Assert.Equal(text.DesiredSize, f.Root.Snapshot!.Results[text].DesiredSize);
        span.Inlines.Add(new LineBreak());
        Assert.Null(f.Root.Snapshot);
        f.Layout();
        span.Inlines.Remove(run);
        f.Layout();
        var removed = f.Root.Snapshot!;
        run.Text = "Detached";
        Assert.Same(removed, f.Root.Snapshot);
        text.Inlines!.Clear();
        f.Layout();
        var cleared = f.Root.Snapshot!;
        span.Inlines.Add(run);
        Assert.Same(cleared, f.Root.Snapshot);
    });

    [Fact]
    public Task InlineInsertionAfterInitialLayoutRebuildsRunsInsteadOfUsingStaleText() => OnUi(() =>
    {
        var text = Text<LookaheadTextBlock>();
        text.Inlines = new InlineCollection();
        using var f = new Fixture(new LookaheadStackPanel { Children = { text } });
        var first = f.Root.Snapshot!;
        var run = new Run(Paragraph) { FontSize = 28 };
        var old = text.Inlines;
        old.Add(run);
        Assert.Null(f.Root.Snapshot);
        f.Layout();
        var expanded = f.Root.Snapshot!;
        Assert.True(expanded.Results[text].MeasuredSize.Height > first.Results[text].MeasuredSize.Height);
        Assert.Equal(text.DesiredSize, expanded.Results[text].DesiredSize);
        var replacement = new Run("Short");
        text.Inlines = new InlineCollection { replacement };
        f.Layout();
        var shortText = f.Root.Snapshot!;
        Assert.True(shortText.Results[text].MeasuredSize.Height < expanded.Results[text].MeasuredSize.Height);
        run.Text = "Detached";
        old.Clear();
        Assert.Same(shortText, f.Root.Snapshot);
        replacement.FontSize = 26;
        Assert.Null(f.Root.Snapshot);
        f.Layout();
        Assert.Equal(text.DesiredSize, f.Root.Snapshot!.Results[text].DesiredSize);
        text.Inlines.Clear();
        f.Layout();
        Assert.Equal(text.DesiredSize, f.Root.Snapshot!.Results[text].DesiredSize);
    });

    [Theory]
    [InlineData(0, 160, false)]
    [InlineData(11, 64, true)]
    [InlineData(8, 120, false)]
    public Task InlineLeafUsesIndependentDimensions(double baseline, int width, bool round) => OnUi(() =>
    {
        CountingText Populate(TextBlock block)
        {
            var leaf = new CountingText
            {
                Width = 72.25, Height = 35.75, Margin = new Thickness(2, 1), UseLayoutRounding = round,
                Text = "badge", BaselineOffset = baseline
            };
            block.UseLayoutRounding = round;
            block.Padding = new Thickness(3, 2);
            block.TextWrapping = TextWrapping.Wrap;
            block.Inlines = new InlineCollection
            {
                new Run("left "), new Span { Inlines = { new InlineUIContainer(leaf) } }, new Run(" right")
            };
            return leaf;
        }
        var native = new TextBlock();
        Populate(native);
        var text = new LookaheadTextBlock();
        var control = Populate(text);
        var available = new Size(width, double.PositiveInfinity);
        native.Measure(available);
        Assert.True(native.DesiredSize.Height > 35);
        Assert.Equal(native.DesiredSize, new LookaheadLayoutBuilder(new LookaheadRoot().Context).Measure(text, LayoutConstraints.AtMost(available)));
        Assert.Equal(0, control.Measures);
        Assert.Equal(0, control.Arrangements);
        text.Measure(new Size(500, 200));
        text.Arrange(new Rect(text.DesiredSize));
        var old = control.Bounds;
        var count = control.Measures;
        Assert.Equal(native.DesiredSize, new LookaheadLayoutBuilder(new LookaheadRoot().Context).Measure(text, LayoutConstraints.AtMost(available)));
        Assert.Equal(old, control.Bounds);
        Assert.Equal(count, control.Measures);
    });

    [Fact]
    public Task ReplacedInlineLeafStopsInvalidating() => OnUi(() =>
    {
        var old = new Border { Width = 26, Height = 31 };
        var embedded = new InlineUIContainer(old);
        var text = new LookaheadTextBlock { Inlines = new InlineCollection { new Run("A"), embedded } };
        using var f = new Fixture(new LookaheadStackPanel { Children = { text } });
        var first = f.Root.Snapshot!;
        Assert.Equal(text.DesiredSize, first.Results[text].DesiredSize);
        old.Height = 80;
        Assert.Null(f.Root.Snapshot);
        f.Layout();
        Assert.True(text.DesiredSize.Height > first.Results[text].DesiredSize.Height);
        var next = new Border { Width = 36, Height = 40 };
        embedded.Child = next;
        f.Layout();
        var snapshot = f.Root.Snapshot!;
        Assert.Equal(text.DesiredSize, snapshot.Results[text].DesiredSize);
        old.Width = 40;
        Assert.Same(snapshot, f.Root.Snapshot);
        TextBlock.SetBaselineOffset(next, 5);
        Assert.Null(f.Root.Snapshot);
        f.Layout();
        Assert.Equal(text.DesiredSize, f.Root.Snapshot!.Results[text].DesiredSize);
    });

    [Fact]
    public Task AutomaticInlineContentRequiresNativeBoundary() => OnUi(() =>
    {
        var part = new CountingText { Text = "natural width" };
        var text = new LookaheadTextBlock { Inlines = new InlineCollection { new InlineUIContainer(part) } };
        var error = Assert.Throws<NotSupportedException>(() =>
            new LookaheadLayoutBuilder(new LookaheadRoot().Context).Measure(text, LayoutConstraints.AtMost(new Size(200, 100))));
        Assert.Contains("LookaheadBoundary", error.Message);
        Assert.Equal(0, part.Measures);
        var boundary = new LookaheadBoundary { Child = text };
        using var f = new Fixture(boundary);
        Assert.True(part.Measures > 0);
        Assert.Equal(text.DesiredSize, f.Root.Snapshot!.Results[boundary].DesiredSize);
        Assert.DoesNotContain(part, f.Root.Snapshot.Results.Keys);
    });

    private sealed class CountingText : LookaheadTextBlock
    {
        public int Measures { get; private set; }
        public int Arrangements { get; private set; }
        protected override Size MeasureOverride(Size availableSize) { Measures++; return base.MeasureOverride(availableSize); }
        protected override Size ArrangeOverride(Size finalSize) { Arrangements++; return base.ArrangeOverride(finalSize); }
    }
}
