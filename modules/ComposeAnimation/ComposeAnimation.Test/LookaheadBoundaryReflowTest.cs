using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public sealed class LookaheadBoundaryReflowTest
{
    private static readonly Thickness Padding = new(9, 5, 7, 3);
    private static readonly Size Start = new(128, 180);
    private static readonly Size End = new(328, 240);

    private sealed class NativeGrid : Grid
    {
        internal List<Size> Offers { get; } = [];

        protected override Size MeasureOverride(Size availableSize)
        {
            Offers.Add(availableSize);
            return base.MeasureOverride(availableSize);
        }
    }

    private static LookaheadBoundary Wrap(Control content) => new()
    {
        Reflow = true,
        Child = content,
        Padding = Padding,
        UseLayoutRounding = false
    };

    private static AnimatedBounds Card(LookaheadBoundary boundary) => new()
    {
        Child = boundary,
        TargetSize = Start,
        BoundsTransform = new BoundsTransform
        {
            Spec = new TweenSpec<Rect>(TimeSpan.FromMilliseconds(200), easing: new LinearEasing())
        },
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        UseLayoutRounding = false
    };

    [Fact]
    public Task GatheringTargets_DoesNotMeasureOrPlaceTheNativeTree() => OnUi(() =>
    {
        var native = new NativeGrid { Children = { new TextBlock { Text = "native" } } };
        var boundary = Wrap(native);
        var card = Card(boundary);
        var builder = new LookaheadLayoutBuilder(new LookaheadRoot().Context);

        Assert.Equal(Start, builder.Measure(card, LayoutConstraints.AtMost(End)));
        builder.Place(card, new Rect(End));
        var snapshot = builder.Build(1, End);

        Assert.Equal(Start, snapshot.Results[boundary].MeasuredSize);
        Assert.Equal(Start, snapshot.Results[boundary].Bounds.Size);
        Assert.DoesNotContain(native, snapshot.Results.Keys);
        Assert.Empty(native.Offers);
        Assert.Equal(default, native.Bounds);
        Assert.Equal(default, native.DesiredSize);
    });

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 80)]
    [InlineData(120, 0)]
    public Task Prediction_RequiresBothAxesFixedBeforeVisitingNativeContent(
        double minWidth, double minHeight) => OnUi(() =>
    {
        var native = new NativeGrid();
        var boundary = Wrap(native);
        var request = new LayoutConstraints(minWidth, 120, minHeight, 80);
        var builder = new LookaheadLayoutBuilder(new LookaheadRoot().Context);

        var error = Assert.Throws<NotSupportedException>(() => builder.Measure(boundary, request));

        Assert.Contains("AnimatedBounds.TargetSize", error.Message);
        Assert.Empty(native.Offers);
    });

    [Theory]
    [InlineData(BoundsParentLayoutMode.AnimatedSize)]
    [InlineData(BoundsParentLayoutMode.TargetSize)]
    public Task NativeGridAndWrappedText_FollowTheCurrentAllocation(BoundsParentLayoutMode mode) => OnUi(() =>
    {
        var text = new TextBlock
        {
            Text = "The quick brown fox jumps over the lazy dog and runs down the path.",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 16,
            UseLayoutRounding = false
        };
        var native = new NativeGrid { Children = { text }, UseLayoutRounding = false };
        var boundary = Wrap(native);
        boundary.ContentAlignment = VisibilityAlignment.BottomEnd;
        var card = Card(boundary);
        card.ParentLayoutMode = mode;
        using var scene = new Scene(card);
        CheckAllocation(Start);
        var initialTextHeight = text.DesiredSize.Height;
        var offersBeforeRetarget = native.Offers.Count;
        int? offersAtPublication = null;
        scene.Root.TargetLayoutUpdated += (_, _) => offersAtPublication = native.Offers.Count;

        card.TargetSize = End;
        scene.Layout();
        var target = scene.Root.Snapshot!;
        Assert.Equal(offersBeforeRetarget, offersAtPublication);
        Assert.Equal(End, target.Results[boundary].Bounds.Size);
        Assert.Null(Lookahead.GetSnapshot(native));
        Assert.Null(Lookahead.TargetFor(text));

        scene.Step(16);
        scene.Step(100);
        var sample = card.CurrentBounds!.Value.Size;
        Assert.InRange(sample.Width, Start.Width + 1, End.Width - 1);
        Assert.InRange(sample.Height, Start.Height + 1, End.Height - 1);
        CheckAllocation(sample);
        Assert.DoesNotContain(End.Deflate(Padding), native.Offers);
        Assert.True(text.DesiredSize.Height < initialTextHeight);
        Assert.Same(target, scene.Root.Snapshot);

        scene.Step(100);
        CheckAllocation(End);
        Assert.Same(target, scene.Root.Snapshot);
        Assert.False(card.IsRunning);

        void CheckAllocation(Size size)
        {
            Assert.Equal(size, boundary.Bounds.Size);
            Assert.Equal(size.Deflate(Padding), native.Offers.Last());
            Assert.Equal(size.Deflate(Padding), native.Bounds.Size);
            Assert.Equal(new Point(Padding.Left, Padding.Top), native.TranslatePoint(default, boundary));
        }
    });

    [Fact]
    public Task NativeContentAndVisibilityChanges_LeaveTheDestinationIntact() => OnUi(() =>
    {
        var child = new Border { Width = 40, Height = 20 };
        var native = new NativeGrid { Children = { child } };
        var boundary = Wrap(native);
        using var scene = new Scene(Card(boundary));
        var target = scene.Root.Snapshot!;
        Assert.Equal(new Size(40, 20), native.DesiredSize);

        child.Width = 90;
        scene.Layout();
        Assert.Equal(new Size(90, 20), native.DesiredSize);
        Assert.Equal(90, child.Bounds.Width);
        Assert.Same(target, scene.Root.Snapshot);

        native.IsVisible = false;
        scene.Layout();
        Assert.Equal(default, native.DesiredSize);
        Assert.Same(target, scene.Root.Snapshot);

        child.Height = 60;
        native.IsVisible = true;
        scene.Root.InvalidateArrange();
        scene.Layout();
        Assert.Equal(new Size(90, 60), native.DesiredSize);
        Assert.Equal(Start.Deflate(Padding), native.Bounds.Size);
        Assert.Same(target, Lookahead.GetSnapshot(boundary));
        Assert.Null(Lookahead.GetSnapshot(native));
    });

    [Fact]
    public Task SwitchingReflowDuringMotion_ChangesTheContentSlotImmediately() => OnUi(() =>
    {
        var native = new NativeGrid();
        var boundary = Wrap(native);
        var card = Card(boundary);
        using var scene = new Scene(card);
        card.TargetSize = End;
        scene.Layout();
        scene.Step(16);
        scene.Step(100);
        var sample = card.CurrentBounds!.Value.Size;
        Assert.NotEqual(End, sample);
        Assert.Equal(sample.Deflate(Padding), native.Bounds.Size);

        boundary.Reflow = false;
        scene.Layout();
        Assert.Equal(End.Deflate(Padding), native.Offers.Last());
        Assert.Equal(End.Deflate(Padding), native.Bounds.Size);
        Assert.Equal(sample, boundary.Bounds.Size);

        boundary.Reflow = true;
        scene.Layout();
        Assert.Equal(sample.Deflate(Padding), native.Offers.Last());
        Assert.Equal(sample.Deflate(Padding), native.Bounds.Size);
        Assert.Equal(End, Lookahead.TargetFor(boundary)!.MeasuredSize);

        scene.Step(100);
        Assert.Equal(End.Deflate(Padding), native.Bounds.Size);
        Assert.False(card.IsRunning);
    });

    [Fact]
    public Task WithoutARoot_NaturalSizingAndStretchRemainNative() => OnUi(() =>
    {
        var native = new NativeGrid { Children = { new Border { Width = 40, Height = 20 } } };
        var boundary = Wrap(native);
        boundary.Measure(Start);
        boundary.Arrange(new Rect(Start));

        Assert.Equal(new Size(40, 20).Inflate(Padding), boundary.DesiredSize);
        Assert.Equal(Start.Deflate(Padding), native.Offers.Last());
        Assert.Equal(Start.Deflate(Padding), native.Bounds.Size);
        Assert.Equal(new Point(9, 5), native.TranslatePoint(default, boundary));
        Assert.Null(Lookahead.GetSnapshot(boundary));
    });

    private sealed class Scene : IDisposable
    {
        private readonly ManualFrameSource _clock = new();
        private readonly Window _window;

        internal LookaheadRoot Root { get; }

        internal Scene(Control child)
        {
            Root = new LookaheadRoot { Width = 400, Height = 300, Child = child, UseLayoutRounding = false };
            _window = new AnimationTestWindow(_clock) { Width = 500, Height = 400, Content = Root };
            _window.Show();
            Layout();
        }

        internal void Layout()
        {
            Dispatcher.UIThread.RunJobs();
            _window.UpdateLayout();
        }

        internal void Step(int milliseconds)
        {
            _clock.AdvanceBy(TimeSpan.FromMilliseconds(milliseconds));
            Layout();
        }

        public void Dispose() => _window.Close();
    }
}
