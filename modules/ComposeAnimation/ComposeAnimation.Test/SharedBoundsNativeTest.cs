using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.Threading;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class SharedBoundsNativeTest
{
    private static TimeSpan Ms(int value) => TimeSpan.FromMilliseconds(value);

    private sealed class ConstraintProbe : Control, IConstrainedLayout
    {
        public LayoutConstraints Actual { get; private set; }
        public Size MeasureConstrained(LayoutConstraints constraints)
        {
            Actual = constraints;
            return new Size(20, 10);
        }
        protected override Size MeasureCore(Size availableSize)
            => ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired)
                ? desired : base.MeasureCore(availableSize);
        protected override Size ArrangeOverride(Size finalSize) => finalSize;
        protected override void ArrangeCore(Rect finalRect)
        {
            if (ConstrainedMeasure.TryArrangeCore(this, finalRect, ArrangeOverride, out var bounds))
            {
                Bounds = bounds;
            }
            else
            {
                base.ArrangeCore(finalRect);
            }
        }
    }

    private sealed class Scene : IDisposable
    {
        public ManualFrameSource Frames { get; } = new();
        public Transition<bool> Parent { get; }
        public SharedBounds From { get; }
        public SharedBounds To { get; }
        public TextBlock FromText { get; }
        public TextBlock ToText { get; }
        public AnimatedVisibility Source { get; }
        public AnimatedVisibility Target { get; }
        public SharedTransitionHost Host { get; }
        public Window Window { get; }

        public Scene()
        {
            Parent = new Transition<bool>(true);
            FromText = Text();
            ToText = Text();
            From = Endpoint(FromText, 120, 160);
            To = Endpoint(ToText, 240, 100);
            Source = Visibility(From, true);
            Target = Visibility(To, false);
            var stage = new Canvas();
            Canvas.SetLeft(Source, 10);
            Canvas.SetTop(Source, 20);
            Canvas.SetLeft(Target, 250);
            Canvas.SetTop(Target, 100);
            stage.Children.Add(Source);
            stage.Children.Add(Target);
            Host = new SharedTransitionHost
            {
                Width = 700,
                Height = 400,
                Transition = Parent,
                PreparationTimeout = Timeout.InfiniteTimeSpan,
                Content = stage
            };
            Window = new AnimationTestWindow(Frames) { Width = 700, Height = 400, Content = Host };
            Window.Show();
            Layout();
            Parent.OnFrame(TimeSpan.Zero);
        }

        public SharedTransitionMotion Start()
        {
            Parent.UpdateTarget(false);
            Layout();
            Assert.Null(Host.LastPreparationError);
            return Assert.Single(Host.Coordinator!.Motions);
        }

        public void Frame(int value)
        {
            Parent.OnFrame(Ms(value));
            Layout();
        }

        public void Layout()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        public void Dispose()
        {
            Window.Close();
            Parent.Dispose();
        }

        private SharedBounds Endpoint(Control content, double width, double height) => new()
        {
            Key = "text",
            Width = width,
            Height = height,
            Content = content,
            ResizeMode = SharedBoundsResizeMode.RemeasureToBounds,
            UseLayoutRounding = false,
            BoundsTransform = new SharedBoundsTransform
            {
                Spec = new TweenSpec<Rect>(Ms(200), easing: new LinearEasing())
            },
            FadeSpec = new TweenSpec<double>(Ms(200), easing: new LinearEasing())
        };

        private static TextBlock Text() => new()
        {
            Text = string.Join(" ", Enumerable.Repeat("Live shared text wraps at the current width.", 5)),
            TextWrapping = TextWrapping.Wrap,
            FontSize = 16,
            Background = Brushes.LightBlue,
            UseLayoutRounding = false
        };

        private AnimatedVisibility Visibility(Control content, bool state) => new()
        {
            Content = content,
            Source = VisibilitySource.From(Parent, value => value == state),
            Enter = EnterTransition.None,
            Exit = ExitTransition.None
        };
    }

    [Fact]
    public Task RemeasureWithoutRoot_ReflowsNativeTextInHostCoordinates() => OnUi(() =>
    {
        using var scene = new Scene();
        var motion = scene.Start();
        Assert.Null(Lookahead.GetSnapshot(scene.From));
        Assert.Null(Lookahead.GetSnapshot(scene.To));
        AssertRect(new Rect(10, 20, 120, 160), motion.Pair.SourceBounds);
        AssertRect(new Rect(250, 100, 240, 100), motion.Pair.TargetBounds);

        scene.Frame(0);
        scene.Frame(100);
        var middle = new Rect(130, 60, 180, 130);
        AssertRect(middle, motion.Bounds.Value);
        AssertRect(middle, SharedLayoutBounds.ReadLayout(scene.From.Capture!, scene.Host)!.Value);
        AssertRect(middle, SharedLayoutBounds.ReadLayout(scene.To.Capture!, scene.Host)!.Value);
        Assert.Equal(middle.Size.Width, scene.FromText.Bounds.Width);
        Assert.Equal(middle.Size.Width, scene.ToText.Bounds.Width);
        Assert.Equal(120, scene.From.Bounds.Width);
        Assert.Equal(240, scene.To.Bounds.Width);
        Assert.Null(Lookahead.GetSnapshot(scene.From));
        Assert.Null(Lookahead.GetSnapshot(scene.To));
        Assert.True(Assert.Single(scene.Host.Overlay!.Items).ReadyToDraw);
        Assert.Null(scene.Host.LastSessionError);
    });

    [Fact]
    public Task NativeTemplate_ReflowsThroughChromeWithTheDestinationReserved() => OnUi(() =>
    {
        using var scene = new Scene();
        TextBlock? text = null;
        var content = "A small room with a view across the mountains. Watch the light change.";
        scene.To.Padding = new Thickness(6);
        scene.To.BorderThickness = new Thickness(2);
        scene.To.ContentTemplate = new FuncDataTemplate<string>((value, _) => new Border
        {
            Padding = new Thickness(4),
            Child = new Grid
            {
                Children =
                {
                    (text = new TextBlock { Text = value, FontSize = 16, TextWrapping = TextWrapping.Wrap })
                }
            }
        });
        scene.To.Content = content;
        var motion = scene.Start();
        scene.Frame(0);
        scene.Frame(100);
        Assert.NotNull(text);
        Assert.Equal(156, text.Bounds.Width);
        Assert.Equal(240, scene.To.DesiredSize.Width);
        Assert.Equal(240, motion.Pair.TargetBounds.Width);
        Assert.True(Assert.Single(scene.Host.Overlay!.Items).ReadyToDraw);
        var middleLines = text.TextLayout.TextLines.Count;

        scene.Parent.OnFrame(Ms(200));
        Assert.True(scene.Host.IsOverlayActive);
        Assert.Equal(156, text.Bounds.Width);
        scene.Layout();
        Assert.True(motion.Session.IsClosed);
        Assert.Equal(216, text.Bounds.Width);
        Assert.True(text.TextLayout.TextLines.Count < middleLines);
        Assert.False(scene.Host.IsOverlayActive);
        Assert.Null(scene.Host.LastSessionError);
    });

    private sealed class Intrinsic : Control
    {
        public double Length
        {
            get;
            set
            {
                field = value;
                InvalidateMeasure();
            }
        }

        public bool RejectSample { get; set; }

        protected override Size MeasureOverride(Size availableSize)
        {
            if (RejectSample && availableSize.Width is > 140 and < 200)
            {
                throw new InvalidOperationException("Rejected intermediate width.");
            }
            return new Size(Length, 100).Constrain(availableSize);
        }
    }

    [Fact]
    public Task IntrinsicEditHiddenBySample_RetargetsOnNextSizeSample() => OnUi(() =>
    {
        using var scene = new Scene();
        var child = new Intrinsic { Length = 240 };
        scene.To.Width = double.NaN;
        scene.To.Content = new Border { Child = new Grid { Children = { child } } };
        var motion = scene.Start();
        scene.Frame(0);
        scene.Frame(100);
        Assert.Equal(180, child.Bounds.Width);
        Assert.Equal(240, scene.To.Bounds.Width);
        child.Length = 300;
        scene.Layout();
        scene.Frame(120);
        Assert.Equal(300, scene.To.Bounds.Width);
        Assert.Equal(300, motion.Pair.TargetBounds.Width);
        Assert.Equal(motion.Bounds.Value.Width, child.Bounds.Width, 4);
        Assert.False(motion.Session.IsClosed);
        scene.Frame(500);
        Assert.True(motion.Session.IsClosed);
        Assert.Equal(300, child.Bounds.Width);
        Assert.Null(scene.Host.LastSessionError);
    });

    [Fact]
    public Task IntrinsicEditDuringFade_RefreshesDestinationBeforeHandoff() => OnUi(() =>
    {
        using var scene = new Scene();
        var child = new Intrinsic { Length = 240 };
        scene.To.Width = double.NaN;
        scene.To.Content = new Border { Child = child };
        scene.From.FadeSpec = new TweenSpec<double>(Ms(400), easing: new LinearEasing());
        var motion = scene.Start();
        scene.Frame(0);
        scene.Frame(200);
        Assert.False(motion.Session.IsClosed);
        Assert.Equal(240, child.Bounds.Width);

        // The last visible constraint masks this change from the parent.
        // The bounds animation has stopped, so there is no further resize.
        child.Length = 300;
        scene.Layout();
        scene.Frame(400);
        Assert.False(motion.Session.IsClosed);
        Assert.Equal(300, motion.Pair.TargetBounds.Width);
        Assert.True(scene.Host.IsOverlayActive);
        scene.Frame(700);
        Assert.True(motion.Session.IsClosed);
        Assert.Equal(300, child.Bounds.Width);
        Assert.Null(scene.Host.LastSessionError);
    });

    [Fact]
    public Task CurrentSizeDoesNotChangeTheNativeSiblingSlot() => OnUi(() =>
    {
        using var scene = new Scene();
        var peer = new Border { Height = 14 };
        scene.Target.Content = null;
        scene.Target.Content = new StackPanel
        {
            Children = { scene.To, peer }
        };
        scene.Layout();
        var motion = scene.Start();
        scene.Frame(0);
        scene.Frame(100);
        Assert.Equal(130, scene.To.Capture!.Bounds.Height);
        Assert.Equal(100, peer.Bounds.Top);
        scene.Frame(200);
        Assert.Equal(100, peer.Bounds.Top);
        Assert.True(motion.Session.IsClosed);
        Assert.Null(scene.Host.LastSessionError);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task NestedRemeasure_ReversesTowardTheRestingEndpoint(bool independentRoot) => OnUi(() =>
    {
        using var scene = new Scene();
        SharedBounds Label() => new()
        {
            Key = "tag",
            Width = 50,
            Height = 35,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            Content = independentRoot ? new LookaheadTextBlock { Text = "tag" } : new TextBlock { Text = "tag" },
            ResizeMode = SharedBoundsResizeMode.RemeasureToBounds,
            BoundsTransform = scene.From.BoundsTransform,
            FadeSpec = scene.From.FadeSpec,
            UseLayoutRounding = false
        };
        Control Container(SharedBounds label) => independentRoot
            ? new LookaheadRoot { Child = new ConstraintBox { Children = { label } } }
            : new Grid { Children = { label } };

        var source = Label();
        var target = Label();
        scene.From.Content = Container(source);
        scene.To.Content = Container(target);
        scene.Layout();
        scene.Parent.UpdateTarget(false);
        scene.Layout();
        var tag = Assert.Single(scene.Host.Coordinator!.Motions, m => Equals(m.Pair.Target.Key, "tag"));
        var left = new Rect(80, 20, 50, 35);
        var right = new Rect(440, 100, 50, 35);
        AssertRect(left, tag.Pair.SourceBounds);
        AssertRect(right, tag.Pair.TargetBounds);
        scene.Frame(0);
        scene.Frame(100);
        var middle = new Rect(260, 60, 50, 35);
        AssertRect(middle, tag.Bounds.Value);
        AssertRect(right, tag.Pair.TargetBounds);
        AssertRect(middle, SharedLayoutBounds.ReadLayout(source.Capture!, scene.Host)!.Value);
        AssertRect(middle, SharedLayoutBounds.ReadLayout(target.Capture!, scene.Host)!.Value);
        Assert.All(scene.Host.Overlay!.Items, item => Assert.True(item.ReadyToDraw));

        scene.Parent.UpdateTarget(true);
        scene.Layout();
        AssertRect(left, tag.Pair.TargetBounds);
        scene.Frame(450);
        Assert.True(tag.Session.IsClosed);
        AssertRect(left, source.ReadLayoutBounds()!.Value);
        Assert.Null(scene.Host.LastSessionError);
    });

    [Fact]
    public Task NativeMeasureException_ReleasesFlightAndRecoversTheEndpoint() => OnUi(() =>
    {
        using var scene = new Scene();
        var child = new Intrinsic { Length = 240 };
        scene.To.Content = child;
        var motion = scene.Start();
        scene.Frame(0);
        child.RejectSample = true;
        Assert.Throws<InvalidOperationException>(() => scene.Frame(100));
        Assert.True(motion.Session.IsClosed);
        Assert.Equal(SharedSessionEndReason.Failed, motion.Session.EndReason);
        Assert.Null(scene.From.FlightBounds);
        Assert.Null(scene.To.FlightBounds);
        Assert.False(scene.Host.IsOverlayActive);
        Assert.NotNull(scene.Host.LastSessionError);
        child.RejectSample = false;
        scene.Layout();
        Assert.Equal(240, child.Bounds.Width);
    });

    [Theory]
    [InlineData(SharedBoundsResizeMode.ScaleToBounds, SharedBoundsResizeMode.RemeasureToBounds)]
    [InlineData(SharedBoundsResizeMode.RemeasureToBounds, SharedBoundsResizeMode.ScaleToBounds)]
    public Task ChangingModeDuringFlight_ReleasesBothEndpoints(SharedBoundsResizeMode initial, SharedBoundsResizeMode next) => OnUi(() =>
    {
        using var scene = new Scene();
        scene.To.ResizeMode = initial;
        var motion = scene.Start();
        scene.Frame(0);
        scene.Frame(60);
        scene.To.ResizeMode = next;
        scene.Layout();
        Assert.True(motion.Session.IsClosed);
        Assert.False(scene.Host.IsOverlayActive);
        Assert.Null(scene.To.FlightBounds);
        Assert.Null(scene.From.FlightBounds);
        Assert.Equal(240, scene.ToText.Bounds.Width);
        Assert.Null(scene.Host.LastSessionError);
    });

    [Fact]
    public Task NativeSourceRemoval_DoesNotLeaveAnInvisibleOrUnfinishableTarget() => OnUi(() =>
    {
        using var scene = new Scene();
        var motion = scene.Start();
        scene.Frame(0);
        scene.Frame(80);
        scene.Source.Content = null;
        scene.Layout();
        Assert.True(motion.Session.IsClosed);
        Assert.Null(scene.From.FlightBounds);
        Assert.Null(scene.To.FlightBounds);
        Assert.False(scene.Host.IsOverlayActive);
        Assert.False(scene.To.Suppress!.IsSuppressed);
        Assert.Equal(240, scene.ToText.Bounds.Width);
        Assert.Null(scene.Host.LastSessionError);
    });

    [Fact]
    public Task ReverseWithFractionalSample_PreservesBothEndpointLayouts() => OnUi(() =>
    {
        using var scene = new Scene();
        var motion = scene.Start();
        scene.Frame(0);
        scene.Frame(67);
        var sample = motion.Bounds.Value;
        Assert.Equal(160.2, sample.Width, 5);
        AssertRect(sample, SharedLayoutBounds.ReadLayout(scene.To.Capture!, scene.Host)!.Value);
        Assert.True(Assert.Single(scene.Host.Overlay!.Items).ReadyToDraw);
        scene.Parent.UpdateTarget(true);
        scene.Layout();
        Assert.Same(motion, Assert.Single(scene.Host.Coordinator!.Motions));
        AssertRect(sample, motion.Bounds.Value);
        AssertRect(new Rect(10, 20, 120, 160), motion.Pair.TargetBounds);
        scene.Frame(400);
        Assert.True(motion.Session.IsClosed);
        Assert.Equal(new Size(120, 160), scene.From.Capture!.Bounds.Size);
        Assert.Null(scene.Host.LastSessionError);
    });

    [Fact]
    public Task FinalHandoff_RetargetsAfterNativeEndpointResizes() => OnUi(() =>
    {
        using var scene = new Scene();
        var motion = scene.Start();
        scene.Frame(0);

        scene.Parent.OnFrame(Ms(200));
        scene.To.Width = 300;
        scene.Layout();

        Assert.False(motion.Session.IsClosed);
        Assert.Equal(1, motion.LayoutRevision);
        Assert.True(scene.Host.IsOverlayActive);

        scene.Frame(400);
        Assert.True(motion.Session.IsClosed);
        Assert.False(scene.Host.IsOverlayActive);
        Assert.Equal(new Size(300, 100), scene.To.Capture!.Bounds.Size);
        Assert.False(scene.To.Suppress!.IsSuppressed);
        Assert.Null(scene.Host.LastSessionError);
    });

    [Fact]
    public Task SameSizeEditDuringHandoff_ShowsLatestNativeContent() => OnUi(() =>
    {
        using var scene = new Scene();
        var motion = scene.Start();
        scene.Frame(0);

        scene.Parent.OnFrame(Ms(200));
        Assert.Equal(SharedSessionState.AwaitingHandoff, motion.Session.State);
        scene.ToText.Text = "Short";
        scene.Layout();

        Assert.Equal(new Rect(250, 100, 240, 100), motion.Pair.TargetBounds);
        Assert.True(scene.ToText.IsMeasureValid);
        Assert.True(scene.ToText.IsArrangeValid);
        Assert.Single(scene.ToText.TextLayout.TextLines);
        Assert.True(motion.Session.IsClosed);
        Assert.False(scene.Host.IsOverlayActive);
        Assert.Null(scene.Host.LastSessionError);
    });

    [Fact]
    public Task ReparentBeforeAttachment_KeepsNativeLayout() => OnUi(() =>
    {
        var endpoint = new SharedBounds
        {
            Width = 120,
            Height = 80,
            ResizeMode = SharedBoundsResizeMode.RemeasureToBounds,
            Content = new TextBlock { Text = "Local shared content" }
        };
        var firstParent = new Grid { Children = { endpoint } };
        endpoint.Measure(new Size(400, 300));
        endpoint.Arrange(new Rect(20, 30, endpoint.DesiredSize.Width, endpoint.DesiredSize.Height));
        Assert.Null(Lookahead.GetSnapshot(endpoint));

        firstParent.Children.Remove(endpoint);
        Assert.Null(Lookahead.GetSnapshot(endpoint));

        var secondParent = new Grid { Children = { endpoint } };
        endpoint.Measure(new Size(300, 200));
        endpoint.Arrange(new Rect(5, 8, endpoint.DesiredSize.Width, endpoint.DesiredSize.Height));
        Assert.Null(Lookahead.GetSnapshot(endpoint));
        AssertRect(new Rect(5, 8, 120, 80), endpoint.Bounds);
    });

    [Fact]
    public Task FirstFullConstraintMeasure_AndReparentedFullMeasure_PreserveMinima() => OnUi(() =>
    {
        var probe = new ConstraintProbe();
        var endpoint = new SharedBounds
        {
            ResizeMode = SharedBoundsResizeMode.RemeasureToBounds,
            Content = probe,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            UseLayoutRounding = false
        };
        var firstParent = new Grid { Children = { endpoint } };
        var constraints = new LayoutConstraints(120, 180, 80, 120);

        Assert.Equal(constraints.MinSize, ConstrainedMeasure.Measure(endpoint, constraints));
        endpoint.Arrange(new Rect(10, 20, constraints.MinSize.Width, constraints.MinSize.Height));
        Assert.Null(Lookahead.GetSnapshot(endpoint));
        Assert.Equal(constraints, probe.Actual);

        firstParent.Children.Remove(endpoint);
        Assert.Null(Lookahead.GetSnapshot(endpoint));
        var secondParent = new Grid { Children = { endpoint } };
        Assert.Equal(constraints.MinSize, ConstrainedMeasure.Measure(endpoint, constraints));
        endpoint.Arrange(new Rect(5, 8, constraints.MinSize.Width, constraints.MinSize.Height));

        Assert.Null(Lookahead.GetSnapshot(endpoint));
        Assert.Equal(constraints, probe.Actual);
    });

    [Fact]
    public Task ScaleToBoundsOutsideRoot_KeepsOrdinaryLayoutPath() => OnUi(() =>
    {
        var content = new Border { Width = 80, Height = 60 };
        var endpoint = new SharedBounds { Width = 120, Height = 90, Content = content };
        endpoint.Measure(new Size(300, 200));
        endpoint.Arrange(new Rect(5, 7, endpoint.DesiredSize.Width, endpoint.DesiredSize.Height));

        Assert.Null(Lookahead.GetSnapshot(endpoint));
        Assert.Equal(new Size(120, 90), endpoint.Bounds.Size);
        Assert.Null(endpoint.FlightBounds);
    });

    private static void AssertRect(Rect expected, Rect actual)
    {
        Assert.Equal(expected.X, actual.X, 5);
        Assert.Equal(expected.Y, actual.Y, 5);
        Assert.Equal(expected.Width, actual.Width, 5);
        Assert.Equal(expected.Height, actual.Height, 5);
    }
}
