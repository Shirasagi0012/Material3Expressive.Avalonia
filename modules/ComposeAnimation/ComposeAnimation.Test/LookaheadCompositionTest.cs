using System.Collections.Specialized;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class LookaheadCompositionTest
{
    private static TweenSpec<T> Tween<T>(int ms) => new(TimeSpan.FromMilliseconds(ms), easing: new LinearEasing());

    private sealed class Fixture : IDisposable
    {
        public ManualFrameSource Frames { get; } = new();
        public LookaheadRoot Root { get; }
        public Window Window { get; }
        public Fixture(Control child)
        {
            Root = new LookaheadRoot { Width = 500, Height = 400, Child = child, UseLayoutRounding = false };
            Window = new AnimationTestWindow(Frames) { Width = 600, Height = 500, Content = Root };
            Window.Show(); Layout();
        }
        public Point Position(Control node) => node.TranslatePoint(default, Root)!.Value;
        public void Layout()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }

        public void Step(int ms)
        {
            Frames.AdvanceBy(TimeSpan.FromMilliseconds(ms));
            Layout();
        }

        public void Dispose() => Window.Close();
    }

    private sealed class MeasuredText : LookaheadTextBlock
    {
        public Size LastConstraints { get; private set; }
        protected override Size MeasureOverride(Size availableSize)
        {
            LastConstraints = availableSize;
            return base.MeasureOverride(availableSize);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RootAndPositionPaddingFollowNativeDecorator(bool round) => OnUi(() =>
    {
        var inner = new Thickness(5.25, 7.75, 11.25, 13.75);
        var outer = new Thickness(10, 20, 30, 40);
        var child = new ConstraintBox { UseLayoutRounding = round };
        var position = new LookaheadPosition
        {
            UseLayoutRounding = round, Child = child, AnimationSpec = Tween<Point>(100)
        };
        using var f = new Fixture(position);
        var reference = new Border { UseLayoutRounding = round };
        var decorator = new Decorator { Child = reference, Padding = inner, UseLayoutRounding = round };
        var root = new Decorator { Child = decorator, Padding = outer, UseLayoutRounding = false };
        var viewport = new Size(500, 400);
        root.Measure(viewport);
        root.Arrange(new Rect(viewport));

        f.Root.Padding = outer;
        position.Padding = inner;
        Assert.Null(f.Root.Snapshot);
        f.Layout();
        var snapshot = f.Root.Snapshot!;
        Assert.Equal(viewport, snapshot.Viewport);
        Assert.Equal(decorator.Bounds, snapshot.Results[position].Bounds);
        var expected = reference.Bounds.Translate(decorator.Bounds.Position - default(Point));
        Assert.Equal(expected, snapshot.Results[child].Bounds);
        f.Step(16); f.Step(50);
        Assert.Equal(new Point(5, 10), f.Position(position));
        Assert.Equal(reference.Bounds, child.Bounds);
        f.Step(50);
        Assert.Equal(expected, new Rect(f.Position(child), child.Bounds.Size));
        Assert.Same(snapshot, f.Root.Snapshot);
    });

    [Fact]
    public Task SizeInsetsBelongToOuterSample() => OnUi(() =>
    {
        var text = new MeasuredText { Text = "Padding", UseLayoutRounding = false };
        var size = new LookaheadSize
        {
            TargetSize = new Size(140, 100), AnimationSpec = Tween<Size>(100),
            Padding = new Thickness(7, 11, 13, 19), Child = text, UseLayoutRounding = false,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top
        };
        using var f = new Fixture(size);
        Assert.Equal(new Size(120, 70), text.LastConstraints);
        size.TargetSize = new Size(240, 180);
        f.Layout();
        var snapshot = f.Root.Snapshot!;
        Assert.Equal(new Rect(7, 11, 220, 150), snapshot.Results[text].Bounds);
        f.Step(16); f.Step(50);
        Assert.Equal(new Size(190, 140), size.Bounds.Size);
        Assert.Equal(new Size(170, 110), text.LastConstraints);
        Assert.Equal(new Rect(7, 11, 170, 110), text.Bounds);
        f.Step(50);
        Assert.Equal(snapshot.Results[text].Bounds, text.Bounds);
        Assert.Same(snapshot, f.Root.Snapshot);
        size.Padding = new Thickness(200);
        f.Layout();
        Assert.Equal(default, text.LastConstraints);
        Assert.Equal(default, text.Bounds.Size);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SizeAndPosition_BothOrders_RemeasureTextAndRetargetWithoutDirtyingPrediction(bool positionInside) => OnUi(() =>
    {
        var text = new MeasuredText
        {
            Text = string.Join(" ", Enumerable.Repeat("Lookahead measures real text during motion.", 6)),
            TextWrapping = TextWrapping.Wrap, FontSize = 16, UseLayoutRounding = false
        };
        var size = new LookaheadSize
        {
            TargetSize = new Size(140, 180), AnimationSpec = Tween<Size>(200),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            UseLayoutRounding = false
        };
        var position = new LookaheadPosition { AnimationSpec = Tween<Point>(100), UseLayoutRounding = false };
        Control outer;
        if (positionInside) { size.Child = position; position.Child = text; outer = size; }
        else { position.Child = size; size.Child = text; outer = position; }
        var host = new OffsetPanel { Children = { outer } };
        using var f = new Fixture(host);
        Assert.Equal(new Size(140, 180), text.LastConstraints);
        var oldLines = text.TextLayout.TextLines.Count;
        host.Offset = new Point(100, 60);
        size.TargetSize = new Size(300, 100);
        f.Layout();
        var target = f.Root.Snapshot!;
        Assert.Equal(new Size(300, 100), target.Results[size].Bounds.Size);
        Assert.Equal(default, f.Position(position));
        f.Step(16); f.Step(50);
        Assert.Equal(new Size(180, 160), size.Bounds.Size);
        Assert.Equal(new Size(180, 160), text.LastConstraints);
        Assert.Equal(new Point(50, 30), f.Position(position));
        Assert.Same(target, f.Root.Snapshot);
        f.Step(50);
        Assert.Equal(new Point(100, 60), f.Position(position));
        Assert.Equal(new Size(220, 140), text.LastConstraints);
        f.Step(50);
        Assert.Equal(new Point(100, 60), f.Position(position));
        Assert.True(text.TextLayout.TextLines.Count < oldLines);
        Assert.Same(target, f.Root.Snapshot);

        var before = size.Bounds.Size;
        host.Offset = new Point(40, 20);
        size.TargetSize = new Size(180, 160);
        text.Text += " New content while moving.";
        f.Layout();
        var retarget = f.Root.Snapshot!;
        Assert.NotSame(target, retarget);
        Assert.Equal(before, size.Bounds.Size);
        Assert.Equal(new Point(100, 60), f.Position(position));
        f.Step(50);
        Assert.Equal(before.Width + (180 - before.Width) / 4, size.Bounds.Width, 5);
        // The completed position run starts with its own first frame after the idle gap.
        f.Step(200);
        Assert.Equal(retarget.Results[size].Bounds.Size, size.Bounds.Size);
        Assert.Equal(retarget.Results[position].Bounds.TopLeft, f.Position(position));
        Assert.Equal(new Size(180, 160), text.LastConstraints);
        Assert.Same(retarget, f.Root.Snapshot);
        Assert.Null(position.RenderTransform);
    });

    [Theory]
    [InlineData(true, HorizontalAlignment.Stretch, VerticalAlignment.Stretch)]
    [InlineData(true, HorizontalAlignment.Center, VerticalAlignment.Bottom)]
    [InlineData(false, HorizontalAlignment.Right, VerticalAlignment.Top)]
    public Task DecoratedTargetMatchesTheNativePresenter(bool round, HorizontalAlignment horizontal,
        VerticalAlignment vertical) => OnUi(() =>
    {
        AnimatedContentSize Create() => new()
        {
            Content = new Border { Width = 80, Height = 40, UseLayoutRounding = round },
            HorizontalContentAlignment = horizontal, VerticalContentAlignment = vertical,
            Padding = new Thickness(4.4, 6.6, 9.4, 10.6), BorderThickness = new Thickness(1.4, 1.6, 2.4, 2.6),
            UseLayoutRounding = round, ContentAlignment = VisibilityAlignment.BottomEnd
        };
        var actual = Create();
        var reference = Create();
        var window = new AnimationTestWindow { Width = 500, Height = 400, Content = reference };
        try
        {
            window.Show();
            window.UpdateLayout();
            var native = (Border)reference.Content!;
            var expected = new Rect(native.TranslatePoint(default, reference)!.Value, native.Bounds.Size);
            using var f = new Fixture(actual);
            var child = (Border)actual.Content!;
            Assert.Equal(reference.DesiredSize, actual.DesiredSize);
            Assert.Equal(expected, f.Root.Snapshot!.Results[child].Bounds);
            Assert.Equal(expected, new Rect(f.Position(child), child.Bounds.Size));
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task EmptyDecoratedTargetIncludesChromeAndRequiresANativeBoundaryForTemplates() => OnUi(() =>
    {
        var host = new AnimatedContentSize
        {
            Padding = new Thickness(7, 12), BorderThickness = new Thickness(3), UseLayoutRounding = false
        };
        var available = new Size(16, 100);
        Assert.Equal(new Size(16, 30), new LookaheadLayoutBuilder(new LookaheadRoot().Context).Measure(host, LayoutConstraints.AtMost(available)));
        host.Template = null;
        Assert.Throws<NotSupportedException>(() => new LookaheadLayoutBuilder(new LookaheadRoot().Context).Measure(host, LayoutConstraints.AtMost(available)));
    });

    [Fact]
    public Task DecoratedContentRetainsTheTargetPresenterDuringFlight() => OnUi(() =>
    {
        var leaf = new Border { Width = 80, Height = 40, UseLayoutRounding = false };
        var child = new LookaheadPosition { Child = leaf, AnimationSpec = Tween<Point>(100), UseLayoutRounding = false };
        var host = new AnimatedContentSize
        {
            Content = child, AnimationSpec = Tween<Size>(200), UseLayoutRounding = false,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            ContentAlignment = VisibilityAlignment.Center, Padding = new Thickness(10), BorderThickness = new Thickness(2)
        };
        using var f = new Fixture(host);
        Assert.Equal(new Size(104, 64), host.Bounds.Size);
        host.Padding = new Thickness(30, 20, 10, 5);
        host.BorderThickness = new Thickness(4, 2);
        leaf.Width = 200;
        Assert.Null(f.Root.Snapshot);
        f.Layout();
        var snapshot = f.Root.Snapshot!;
        Assert.Equal(new Size(248, 69), snapshot.Results[host].Bounds.Size);
        Assert.Equal(new Rect(34, 22, 200, 40), snapshot.Results[child].Bounds);
        f.Step(16); f.Step(50);
        Assert.Equal(new Size(140, 65.25), host.Bounds.Size);
        Assert.Equal(new Size(200, 40), leaf.Bounds.Size);
        Assert.Equal(new Point(23, 17), f.Position(child));
        f.Step(50);
        Assert.Equal(new Point(34, 22), f.Position(child));
        f.Step(100);
        Assert.Equal(snapshot.Results[host].Bounds.Size, host.Bounds.Size);
        Assert.Equal(snapshot.Results[child].Bounds.TopLeft, f.Position(child));
        Assert.Same(snapshot, f.Root.Snapshot);
    });

    [Fact]
    public Task AnimatedContentSize_TemplateBridge_CompensatesAlignmentWhileParentContinuesResizing() => OnUi(() =>
    {
        var leaf = new Border { Width = 80, Height = 40 };
        var child = new LookaheadPosition { Child = leaf, AnimationSpec = Tween<Point>(100), UseLayoutRounding = false };
        var content = new AnimatedContentSize
        {
            Content = child, ContentAlignment = VisibilityAlignment.Center,
            AnimationSpec = Tween<Size>(200), HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top, UseLayoutRounding = false, ClipToBounds = false
        };
        var parent = new LookaheadPosition { Child = content, AnimationSpec = Tween<Point>(200), UseLayoutRounding = false };
        var host = new OffsetPanel { Children = { parent } };
        using var f = new Fixture(host);
        host.Offset = new Point(100, 60);
        leaf.Width = 240; leaf.Height = 120;
        f.Layout();
        var snapshot = f.Root.Snapshot!;
        f.Step(16); f.Step(50);
        Assert.Equal(new Size(120, 60), content.Bounds.Size);
        Assert.Equal(new Size(240, 120), leaf.Bounds.Size); // ACS retains upstream measurement semantics.
        Assert.Equal(new Point(25, 15), f.Position(parent));
        Assert.Equal(new Point(50, 30), f.Position(child));
        f.Step(50);
        Assert.Equal(new Point(100, 60), f.Position(child));
        f.Step(50);
        Assert.Equal(new Point(100, 60), f.Position(child));
        Assert.Equal(75, f.Position(parent).X, 5);
        Assert.Equal(45, f.Position(parent).Y, 5);
        f.Step(50);
        Assert.Equal(snapshot.Results[child].Bounds.TopLeft, f.Position(child));
        Assert.Equal(snapshot.Results[content].Bounds.Size, content.Bounds.Size);
        Assert.Same(snapshot, f.Root.Snapshot);
    });

    [Fact]
    public Task CustomProtocol_ProjectedCollectionPropertiesExternalInputsAndUnsubscribe() => OnUi(() =>
    {
        var first = new LookaheadPosition { Child = new Border { Width = 30, Height = 20 }, AnimationSpec = Tween<Point>(100) };
        var host = new OffsetPanel { Children = { first } };
        using var f = new Fixture(host);
        var snapshot = f.Root.Snapshot!;
        var second = new Border { Width = 50, Height = 25 };
        host.Children.Add(second); f.Layout();
        Assert.NotSame(snapshot, f.Root.Snapshot);
        Assert.True(f.Root.Snapshot!.Results.ContainsKey(second));
        host.InvalidateMeasure();
        host.Offset = new Point(40, 30); // must notify even while already measure-invalid
        f.Layout();
        Assert.Equal(new Point(40, 30), f.Root.Snapshot.Results[first].Bounds.TopLeft);
        host.SetExternalOffset(new Point(70, 50)); f.Layout();
        var target = f.Root.Snapshot;
        Assert.Equal(new Point(70, 50), target!.Results[first].Bounds.TopLeft);
        f.Step(16); f.Step(100);
        Assert.Equal(new Point(70, 50), f.Position(first));
        Assert.Same(target, f.Root.Snapshot);
        second.IsVisible = false;
        f.Layout();
        Assert.DoesNotContain(second, f.Root.Snapshot!.Results.Keys);
        Assert.Null(Lookahead.GetSnapshot(second));
        second.IsVisible = true;
        f.Layout();
        Assert.Equal(new Point(70, 50), f.Root.Snapshot!.Results[second].Bounds.TopLeft);
        host.Children.Remove(second); f.Layout();
        target = f.Root.Snapshot;
        second.Width = 90; f.Layout();
        Assert.Same(target, f.Root.Snapshot);
        f.Root.Child = new Border { Width = 10, Height = 10 }; f.Layout();
        target = f.Root.Snapshot;
        host.SetExternalOffset(default); host.Children.Clear(); f.Layout();
        Assert.Same(target, f.Root.Snapshot);
    });

    [Fact]
    public Task ResizingStackChild_SiblingPositionFinishesBeforeItsActualSlotStopsChanging() => OnUi(() =>
    {
        var size = new LookaheadSize
        {
            TargetSize = new Size(100, 40), Child = new LookaheadTextBlock { Text = "Resize" },
            AnimationSpec = Tween<Size>(200), HorizontalAlignment = HorizontalAlignment.Left,
            UseLayoutRounding = false
        };
        var sibling = new LookaheadPosition
        {
            Child = new Border { Width = 40, Height = 20 }, AnimationSpec = Tween<Point>(100),
            HorizontalAlignment = HorizontalAlignment.Left, UseLayoutRounding = false
        };
        var stack = new LookaheadStackPanel { Spacing = 10, Children = { size, sibling }, UseLayoutRounding = false };
        using var f = new Fixture(stack);
        Assert.Equal(new Point(0, 50), f.Position(sibling));
        size.TargetSize = new Size(200, 140); f.Layout();
        var target = f.Root.Snapshot!;
        Assert.Equal(new Point(0, 150), target.Results[sibling].Bounds.TopLeft);
        f.Step(16); f.Step(50);
        Assert.Equal(65, size.Bounds.Height, 5);
        Assert.Equal(100, f.Position(sibling).Y, 5);
        f.Step(50); f.Step(50);
        Assert.Equal(115, size.Bounds.Height, 5);
        Assert.Equal(150, f.Position(sibling).Y, 5);
        Assert.Same(target, f.Root.Snapshot);
        f.Step(50);
        Assert.Equal(target.Results[size].Bounds.Size, size.Bounds.Size);
        Assert.Equal(target.Results[sibling].Bounds.TopLeft, f.Position(sibling));
    });

    [Fact]
    public Task NaturalSize_UsesIndependentTargetAndTracksViewportConstraints() => OnUi(() =>
    {
        var text = new MeasuredText { Text = "Short", TextWrapping = TextWrapping.Wrap, FontSize = 16, UseLayoutRounding = false };
        var size = new LookaheadSize
        {
            Child = text, AnimationSpec = Tween<Size>(100),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            UseLayoutRounding = false
        };
        using var f = new Fixture(size);
        var initial = size.Bounds.Size;
        text.Text = string.Join(" ", Enumerable.Repeat("A much longer piece of text", 8));
        f.Layout();
        var target = f.Root.Snapshot!;
        var destination = target.Results[size].Bounds.Size;
        Assert.True(destination.Width > initial.Width);
        f.Step(16); f.Step(50);
        Assert.Equal((initial.Width + destination.Width) / 2, text.LastConstraints.Width, 5);
        Assert.Same(target, f.Root.Snapshot);
        f.Root.Width = 180; f.Layout();
        var retarget = f.Root.Snapshot!;
        Assert.True(size.Bounds.Width <= 180);
        f.Step(100);
        Assert.Equal(retarget.Results[size].Bounds.Size, size.Bounds.Size);
        Assert.Same(retarget, f.Root.Snapshot);
    });


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SizeApproach_FailedTargetDoesNotRestartEachLayout(bool cancellation) => OnUi(() =>
    {
        var error = cancellation ? (Exception)new OperationCanceledException("spec") : new InvalidOperationException("spec");
        var spec = new BrokenSpec<Size>(error);
        var size = new LookaheadSize
        {
            TargetSize = new Size(100, 80), AnimationSpec = spec,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top
        };
        using var f = new Fixture(size);
        size.TargetSize = new Size(200, 160); f.Layout();
        Assert.Same(error, ((AnimationTestWindow)TopLevel.GetTopLevel(size)!).AnimationRoot.Diagnostics.LastError);
        Assert.Equal(new Size(200, 160), size.Bounds.Size);
        var calls = spec.Calls;
        var snapshot = f.Root.Snapshot;
        for (var i = 0; i < 3; i++) { size.InvalidateMeasure(); f.Layout(); }
        Assert.Equal(calls, spec.Calls);
        Assert.Same(snapshot, f.Root.Snapshot);
        Assert.Equal(0, f.Frames.PendingFrameCount);
        size.AnimationSpec = Tween<Size>(100); f.Layout();
        size.TargetSize = new Size(100, 80); f.Layout(); f.Step(16); f.Step(50);
        Assert.Equal(new Size(150, 120), size.Bounds.Size);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task PositionApproach_FailedTargetSnapsOnceAndAChangedRequestCanAnimate(bool cancellation) => OnUi(() =>
    {
        Exception error = cancellation ? new OperationCanceledException("spec") : new InvalidOperationException("spec");
        var spec = new BrokenSpec<Point>(error);
        var spacer = new Border { Width = 40, Height = 20 };
        var mover = new LookaheadPosition
        {
            AnimationSpec = spec,
            Child = new Border { Width = 40, Height = 20 }
        };
        using var f = new Fixture(new LookaheadStackPanel { Children = { spacer, mover } });
        var errors = new List<Exception>();
        ((AnimationTestWindow)f.Window).AnimationRoot.AnimationFailed += (_, e) => errors.Add(e.Exception);

        spacer.Height = 100;
        f.Layout();
        Assert.Same(error, Assert.Single(errors));
        Assert.Equal(100, f.Position(mover).Y);
        var calls = spec.Calls;
        var snapshot = f.Root.Snapshot;
        for (var i = 0; i < 3; ++i)
        {
            Lookahead.InvalidateApproachArrange(mover);
            f.Layout();
        }
        Assert.Single(errors);
        Assert.Equal(calls, spec.Calls);
        Assert.Same(snapshot, f.Root.Snapshot);
        Assert.Equal(0, f.Frames.PendingFrameCount);

        mover.AnimationSpec = Tween<Point>(100);
        spacer.Height = 20;
        f.Layout();
        f.Step(16);
        f.Step(50);
        Assert.Equal(60, f.Position(mover).Y, 5);
        f.Step(50);
        Assert.Equal(20, f.Position(mover).Y);
        Assert.Equal(0, f.Frames.PendingFrameCount);
    });

    private sealed class BrokenSpec<T>(Exception error) : IFiniteAnimationSpec<T>
    {
        public int Calls { get; private set; }
        public IVectorizedFiniteAnimationSpec Vectorize(ITwoWayConverter<T> converter)
        {
            Calls++;
            throw error;
        }
    }

    [Fact]
    public Task SizeApproach_HideDetachAndOutsideScope_ReleaseFramesAndInitializeAtTarget() => OnUi(() =>
    {
        var size = new LookaheadSize
        {
            TargetSize = new Size(100, 80), Child = new LookaheadTextBlock { Text = "Text" },
            AnimationSpec = Tween<Size>(100), HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };
        using var f = new Fixture(size);
        size.TargetSize = new Size(200, 160); f.Layout(); f.Step(16); f.Step(50);
        Assert.True(f.Frames.PendingFrameCount > 0);
        size.IsVisible = false; f.Layout();
        Assert.Equal(0, f.Frames.PendingFrameCount);
        size.IsVisible = true; f.Layout();
        Assert.Equal(new Size(200, 160), size.Bounds.Size);
        size.TargetSize = new Size(100, 80); f.Layout(); f.Step(16);
        f.Window.Content = null;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs(); // released at the drain (D17), not on detach
        Assert.Equal(0, f.Frames.PendingFrameCount);
        f.Root.Child = null;
        f.Window.Content = size; f.Layout();
        Assert.Equal(new Size(100, 80), size.Bounds.Size);
        Assert.Equal(0, f.Frames.PendingFrameCount);
    });

    private sealed class OffsetPanel : LookaheadPanel, ILookaheadTargetInvalidationSource
    {
        public static readonly StyledProperty<Point> OffsetProperty =
            AvaloniaProperty.Register<OffsetPanel, Point>(nameof(Offset));

        static OffsetPanel()
        {
            AffectsMeasure<OffsetPanel>(OffsetProperty);
        }

        public Point Offset
        {
            get => GetValue(OffsetProperty);
            set => SetValue(OffsetProperty, value);
        }

        private Point? _external;
        public event EventHandler? TargetMeasureInvalidated;

        public void SetExternalOffset(Point offset)
        {
            _external = offset;
            InvalidateMeasure();
            TargetMeasureInvalidated?.Invoke(this, EventArgs.Empty);
        }

        protected override IEnumerable<Control> LookaheadChildren => Children.Select(c => c);
        protected override INotifyCollectionChanged LookaheadChildrenChanged => Children;
        protected override IEnumerable<AvaloniaProperty> LookaheadProperties => [OffsetProperty];

        protected override LookaheadMeasureResult MeasureLayout(
            LookaheadMeasureContext context, LayoutConstraints constraints)
        {
            var children = Children.Select(c => context.Measure(c, constraints.Loosen())).ToArray();
            var offset = _external ?? Offset;
            return context.Layout(constraints.MaxSize, placement =>
            {
                foreach (var child in children)
                {
                    placement.Arrange(child, new Rect(offset, child.DesiredSize));
                }
            });
        }
    }
}
