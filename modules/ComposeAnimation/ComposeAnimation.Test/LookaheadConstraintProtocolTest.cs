using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace ComposeAnimation.Test;

public class LookaheadConstraintProtocolTest
{

    private class Probe : Control, ILookaheadLayoutNode
    {
        public int ActualMeasures { get; private set; }
        public int TargetMeasures { get; private set; }
        public Size LastMaximum { get; private set; }
        public LayoutConstraints LastFull { get; private set; }
        public LayoutConstraints LastTarget { get; private set; }
        public Size Natural { get; set; } = new(30, 20);
        public bool Throw { get; set; }
        public bool Bridge { get; set; } = true;
        public bool BadArrange { get; set; }
        public Probe()
        {
            UseLayoutRounding = false;
            HorizontalAlignment = HorizontalAlignment.Left;
            VerticalAlignment = VerticalAlignment.Top;
        }
        public IEnumerable<Control> LookaheadChildren => [];
        public Size MeasureLookahead(LookaheadLayoutBuilder builder, LayoutConstraints constraints)
        {
            TargetMeasures++;
            LastTarget = constraints;
            return Natural;
        }
        public void ArrangeLookahead(LookaheadLayoutBuilder builder, Rect bounds) { }
        public Size MeasureConstrained(LayoutConstraints constraints)
        {
            LastFull = constraints;
            return MeasureOverride(constraints.MaxSize);
        }
        protected override Size MeasureOverride(Size availableSize)
        {
            ActualMeasures++;
            LastMaximum = availableSize;
            if (Throw) throw new InvalidOperationException("Measure failure");
            return Natural;
        }
        protected override Size MeasureCore(Size availableSize)
            => Bridge && ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired) ? desired : base.MeasureCore(availableSize);
        protected override Size ArrangeOverride(Size finalSize) => BadArrange ? default : finalSize;
        protected override void ArrangeCore(Rect finalRect)
        {
            if (ConstrainedMeasure.TryArrangeCore(this, finalRect, ArrangeOverride, out var bounds)) Bounds = bounds;
            else base.ArrangeCore(finalRect);
        }
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            ConstrainedMeasure.Forget(this);
            base.OnDetachedFromVisualTree(e);
        }
    }

    private sealed class ConstraintHost : LookaheadDecorator
    {
        public static readonly StyledProperty<LayoutConstraints?> ConstraintsProperty =
            AvaloniaProperty.Register<ConstraintHost, LayoutConstraints?>(nameof(Constraints));

        static ConstraintHost()
        {
            AffectsMeasure<ConstraintHost>(ConstraintsProperty);
        }

        public LayoutConstraints? Constraints
        {
            get => GetValue(ConstraintsProperty);
            set => SetValue(ConstraintsProperty, value);
        }

        private LayoutConstraints? _sample;

        protected override IEnumerable<AvaloniaProperty> LookaheadProperties => [ConstraintsProperty];

        public void SetApproach(LayoutConstraints sample)
        {
            _sample = sample;
            Lookahead.InvalidateApproachMeasure(this);
        }

        protected override LookaheadMeasureResult MeasureLayout(
            LookaheadMeasureContext context, LayoutConstraints constraints) =>
            MeasureChild(context, constraints, Constraints);

        protected override LookaheadMeasureResult MeasureApproach(
            LookaheadMeasureContext context, LayoutConstraints constraints) =>
            MeasureChild(context, constraints, _sample ?? Constraints);

        private LookaheadMeasureResult MeasureChild(
            LookaheadMeasureContext context, LayoutConstraints constraints, LayoutConstraints? request)
        {
            if (Child == null)
            {
                return context.Layout(constraints.MinSize);
            }
            var input = request is { } value ? constraints.Constrain(value) : constraints.Loosen();
            var child = context.Measure(Child, input);
            return context.Layout(constraints.Constrain(child.DesiredSize), placement =>
                placement.Arrange(child, new Rect(placement.FinalSize)));
        }
    }

    private sealed class Fixture : IDisposable
    {
        public LookaheadRoot Root { get; }
        public Window Window { get; }
        public Fixture(Control child)
        {
            Root = new LookaheadRoot { Width = 400, Height = 300, Child = child, UseLayoutRounding = false };
            Window = new AnimationTestWindow() { Width = 500, Height = 400, Content = Root };
            Window.Show(); Layout();
        }
        public void Layout() { Dispatcher.UIThread.RunJobs(); Window.UpdateLayout(); }
        public Rect Actual(Control node) => new(node.TranslatePoint(default, Root)!.Value, node.Bounds.Size);
        public void Dispose() => Window.Close();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public Task SizeKeepsMinimumsInBothPasses(int padding) => OnUi(() =>
    {
        var probe = new Probe();
        var size = new LookaheadSize { Child = probe, UseLayoutRounding = false, Padding = new Thickness(padding),
            TargetSize = new Size(80, 60), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var input = new LayoutConstraints(70, 120, 40, 100);
        using var f = new Fixture(new ConstraintHost { Constraints = input, Child = size });
        var expected = LayoutConstraints.Fixed(new Size(80, 60).Deflate(size.Padding));
        Assert.Equal(expected, probe.LastTarget);
        Assert.Equal(expected, probe.LastFull);
        Assert.Equal(expected.MaxSize, probe.Bounds.Size);
        Assert.Equal(f.Root.Snapshot!.Results[probe].Bounds, f.Actual(probe));
    });

    [Fact]
    public Task WrapperInsetsShiftConstraintsInBothPasses() => OnUi(() =>
    {
        var probe = new Probe();
        var position = new LookaheadPosition { Child = probe, UseLayoutRounding = false, Padding = new Thickness(5, 7, 8, 9) };
        var input = new LayoutConstraints(70, 120, 40, 100);
        using var f = new Fixture(new ConstraintHost { Constraints = input, Child = position });
        var expected = new LayoutConstraints(57, 107, 24, 84);
        Assert.Equal(expected, probe.LastTarget);
        Assert.Equal(expected, probe.LastFull);
        Assert.Equal(input.MinSize, position.DesiredSize);
        Assert.Equal(f.Root.Snapshot!.Results[probe].Bounds, f.Actual(probe));
    });

    [Fact]
    public Task TargetPass_IsIndependentAndPublishesFullConstraints() => OnUi(() =>
    {
        var probe = new Probe();
        ConstrainedMeasure.Measure(probe, new Size(300, 200));
        probe.Arrange(new Rect(probe.DesiredSize));
        var bounds = probe.Bounds;
        var desired = probe.DesiredSize;
        var builder = new LookaheadLayoutBuilder(new LookaheadRoot().Context);
        var constraints = LayoutConstraints.Fixed(new Size(120, 100));
        Assert.Equal(new Size(120, 100), builder.Measure(probe, constraints));
        builder.Place(probe, new Rect(10, 20, 200, 200));
        var snapshot = builder.Build(1, new Size(200, 200));
        Assert.Equal(constraints, snapshot.Results[probe].Constraints);
        Assert.Equal(new Rect(10, 20, 120, 100), snapshot.Results[probe].Bounds);
        Assert.Equal(bounds, probe.Bounds);
        Assert.Equal(desired, probe.DesiredSize);
        Assert.Equal(1, probe.ActualMeasures);
        Assert.Equal(1, probe.TargetMeasures);
        ConstrainedMeasure.Measure(probe, constraints);
        probe.Arrange(new Rect(10, 20, 200, 200));
        Assert.Equal(snapshot.Results[probe].Bounds, probe.Bounds);
    });

    [Fact]
    public Task MinimumOnlyChanges_InvalidateNativeCache_AndNativeModeClearsThem() => OnUi(() =>
    {
        var probe = new Probe();
        var first = new LayoutConstraints(100, 300, 80, 200);
        var second = new LayoutConstraints(180, 300, 120, 200);
        Assert.Equal(new Size(100, 80), ConstrainedMeasure.Measure(probe, first));
        ConstrainedMeasure.Measure(probe, first);
        Assert.Equal(1, probe.ActualMeasures);
        Assert.Equal(new Size(180, 120), ConstrainedMeasure.Measure(probe, second));
        Assert.Equal(2, probe.ActualMeasures);
        Assert.Equal(second, probe.LastFull);
        Assert.Equal(probe.Natural, ConstrainedMeasure.Measure(probe, second.MaxSize));
        Assert.Equal(3, probe.ActualMeasures);
        Assert.Null(ConstrainedMeasure.ActualConstraints(probe));
        Assert.Equal(new Size(100, 80), ConstrainedMeasure.Measure(probe, first));
        Assert.Equal(4, probe.ActualMeasures);
    });

    [Fact]
    public Task FullConstraintsWinLocalPreferences_WithoutChangingProperties_AndNativeRestoresThem() => OnUi(() =>
    {
        var probe = new Probe { Width = 300, MinHeight = 150, MaxHeight = 100 };
        var propertyChanges = new List<AvaloniaProperty>();
        probe.PropertyChanged += (_, e) => propertyChanges.Add(e.Property);
        var fixedSize = LayoutConstraints.Fixed(new Size(120, 80));
        ConstrainedMeasure.Measure(probe, fixedSize);
        probe.Arrange(new Rect(fixedSize.MaxSize));
        Assert.Equal(fixedSize, probe.LastFull);
        Assert.Equal(fixedSize.MaxSize, probe.Bounds.Size);
        Assert.Equal(300, probe.Width);
        Assert.DoesNotContain(Layoutable.WidthProperty, propertyChanges);
        Assert.DoesNotContain(Layoutable.MinHeightProperty, propertyChanges);
        ConstrainedMeasure.Measure(probe, fixedSize.MaxSize); // identical native cache key, different mode
        probe.Arrange(new Rect(fixedSize.MaxSize));
        Assert.Equal(new Size(300, 150), probe.LastMaximum);
        Assert.Equal(new Size(300, 150), probe.Bounds.Size);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task BoxConsumesOrPropagatesMinima_InBothPasses(bool propagate) => OnUi(() =>
    {
        var probe = new Probe();
        var box = new ConstraintBox { PropagateMinConstraints = propagate, UseLayoutRounding = false, Children = { probe } };
        var constraints = LayoutConstraints.Fixed(new Size(200, 140));
        var host = new ConstraintHost { Child = box, Constraints = constraints };
        using var f = new Fixture(host);
        Assert.Equal(propagate ? constraints : constraints.Loosen(), probe.LastFull);
        Assert.Equal(probe.LastFull, probe.LastTarget);
        Assert.Equal(constraints.MaxSize, box.DesiredSize);
        Assert.Equal(constraints.MaxSize, box.Bounds.Size);
        Assert.Equal(f.Root.Snapshot!.Results[probe].Bounds, f.Actual(probe));
        box.PropagateMinConstraints = !propagate; f.Layout();
        Assert.Equal(!propagate ? constraints : constraints.Loosen(), probe.LastFull);
    });

    [Theory]
    [InlineData(Orientation.Vertical)]
    [InlineData(Orientation.Horizontal)]
    public Task StackConsumesMinimaAndUnboundsStackingAxis_InBothPasses(Orientation orientation) => OnUi(() =>
    {
        var probe = new Probe();
        var stack = new LookaheadStackPanel { Orientation = orientation, Children = { probe }, UseLayoutRounding = false };
        using var f = new Fixture(new ConstraintHost { Child = stack, Constraints = LayoutConstraints.Fixed(new Size(200, 140)) });
        var expected = orientation == Orientation.Vertical ? new LayoutConstraints(0, 200, 0, double.PositiveInfinity)
            : new LayoutConstraints(0, double.PositiveInfinity, 0, 140);
        Assert.Equal(expected, probe.LastFull);
        Assert.Equal(expected, probe.LastTarget);
        Assert.Equal(new Size(200, 140), stack.Bounds.Size);
        Assert.Equal(f.Root.Snapshot!.Results[probe].Bounds, f.Actual(probe));
    });

    private sealed class MeasuredText : LookaheadTextBlock
    {
        public Size ActualMaximum { get; private set; }
        protected override Size MeasureOverride(Size availableSize)
        {
            ActualMaximum = availableSize;
            return base.MeasureOverride(availableSize);
        }
    }

    [Fact]
    public Task TextRemeasuresUnderFullConstraint_NotOnlyResizedDuringArrange() => OnUi(() =>
    {
        var text = new MeasuredText
        {
            Text = "Actual text must wrap at the constrained width even with a larger local Width.",
            Width = 300, TextWrapping = TextWrapping.Wrap, FontSize = 16, UseLayoutRounding = false
        };
        var host = new ConstraintHost { Child = text, Constraints = LayoutConstraints.Fixed(new Size(120, 180)) };
        using var f = new Fixture(host);
        Assert.Equal(new Size(120, 180), text.ActualMaximum);
        Assert.Equal(new Size(120, 180), text.Bounds.Size);
        Assert.Equal(300, text.Width);
        var lines = text.TextLayout.TextLines.Count;
        host.Constraints = LayoutConstraints.Fixed(new Size(240, 180)); f.Layout();
        Assert.Equal(new Size(240, 180), text.ActualMaximum);
        Assert.True(text.TextLayout.TextLines.Count < lines);
        Assert.Equal(f.Root.Snapshot!.Results[text].Bounds, f.Actual(text));
        host.Constraints = null; f.Layout();
        Assert.Equal(300, text.ActualMaximum.Width);
        Assert.Equal(300, text.Bounds.Width);
        Assert.Equal(300, f.Root.Snapshot!.Results[text].Constraints.MaxWidth);
    });

    [Fact]
    public Task MarginAlignmentAndFractionalFixedSize_UseIdenticalTargetAndActualGeometry() => OnUi(() =>
    {
        var probe = new Probe
        {
            Margin = new Thickness(3.5, 4.5), HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom, UseLayoutRounding = true
        };
        var constraints = LayoutConstraints.Fixed(new Size(150.25, 100.25));
        using var f = new Fixture(new ConstraintHost { Child = probe, Constraints = constraints });
        Assert.Equal(constraints.MaxSize, probe.DesiredSize);
        Assert.Equal(f.Root.Snapshot!.Results[probe].Bounds, f.Actual(probe));
        Assert.Equal(probe.LastTarget, probe.LastFull);
        probe.InvalidateMeasure(); f.Layout(); // Layout manager direct remeasure must keep the four-bound request.
        Assert.Equal(f.Root.Snapshot.Results[probe].Bounds, f.Actual(probe));
    });

    [Theory]
    [InlineData(BoundsParentLayoutMode.AnimatedSize)]
    [InlineData(BoundsParentLayoutMode.TargetSize)]
    public Task FirstBoundsMeasurement_RespectsParentMinimaAndMarginsBeforeAndAfterChildRemeasure(
        BoundsParentLayoutMode mode) => OnUi(() =>
    {
        var content = new Probe();
        var card = new AnimatedBounds
        {
            Child = content,
            TargetSize = new Size(20, 10),
            Margin = new Thickness(5, 3),
            ParentLayoutMode = mode,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };
        var request = new LayoutConstraints(100, 160, 80, 120);
        using var fixture = new Fixture(new ConstraintHost { Child = card, Constraints = request });
        var target = fixture.Root.Snapshot!;
        var expected = new Rect(5, 3, 90, 74);

        Assert.Equal(request.MinSize, card.DesiredSize);
        Assert.Equal(request.MinSize, target.Results[card].DesiredSize);
        Assert.Equal(expected, target.Results[card].Bounds);
        Assert.Equal(expected, card.CurrentBounds);
        Assert.Equal(LayoutConstraints.Fixed(expected.Size), content.LastFull);

        content.InvalidateMeasure();
        content.Measure(expected.Size);
        fixture.Layout();
        Assert.Same(target, fixture.Root.Snapshot);
        Assert.Equal(LayoutConstraints.Fixed(expected.Size), content.LastFull);
        Assert.Equal(expected, fixture.Actual(content));
        Assert.False(card.IsRunning);
    });

    [Fact]
    public Task LeavingRootAndChangingParent_ClearConstraintState() => OnUi(() =>
    {
        var probe = new Probe { Width = 300 };
        var host = new ConstraintHost { Child = probe, Constraints = LayoutConstraints.Fixed(new Size(120, 100)) };
        using var f = new Fixture(host);
        Assert.Equal(120, probe.Bounds.Width);
        host.Child = null; f.Layout();
        var native = new Border { Child = probe };
        f.Window.Content = native; f.Layout();
        Assert.Equal(300, probe.LastMaximum.Width);
        Assert.Equal(300, probe.Bounds.Width);
        Assert.Null(ConstrainedMeasure.ActualConstraints(probe));
    });

    [Fact]
    public Task OpaqueLeaves_RequireExplicitFallbackAndLooseMinima() => OnUi(() =>
    {
        var leaf = new Border { Width = 50, Height = 30 };
        var full = LayoutConstraints.Fixed(new Size(100, 80));
        Assert.Throws<NotSupportedException>(() => ConstrainedMeasure.Measure(leaf, full));
        Assert.Throws<NotSupportedException>(() => ConstrainedMeasure.MeasureChild(leaf, full));
        var root = new LookaheadRoot { Child = leaf };
        Assert.Throws<NotSupportedException>(() => new LookaheadLayoutBuilder(root.Context).Measure(leaf, full));
        Assert.Throws<NotSupportedException>(() => new LookaheadLayoutBuilder(root.Context).MeasureChild(leaf, full));
        var builder = new LookaheadLayoutBuilder(root.Context);
        Assert.Equal(builder.MeasureChild(leaf, full.Loosen()), ConstrainedMeasure.MeasureChild(leaf, full.Loosen()));
        builder.Place(leaf, new Rect(full.MaxSize));
        var result = builder.Build(1, full.MaxSize).Results[leaf];
        Assert.Equal(LayoutConstraints.Fixed(new Size(50, 30)), result.Constraints);
        Assert.Equal(new Size(50, 30), result.Bounds.Size);
    });

    [Fact]
    public Task SameMaximumRemeasurePreservesMinimaUntilANativeRequest() => OnUi(() =>
    {
        var entry = new LookaheadSize { Child = new Probe(), UseLayoutRounding = false };
        var incoming = new LayoutConstraints(100, 160, 80, 120);
        entry.TargetSize = new Size(20, 10);
        Assert.Equal(incoming.MinSize, ConstrainedMeasure.Measure(entry, incoming));
        entry.Arrange(new Rect(incoming.MaxSize));
        entry.TargetSize = new Size(30, 20);
        Assert.Equal(incoming.MinSize, ConstrainedMeasure.Measure(entry, incoming));
        entry.Arrange(new Rect(incoming.MaxSize));
        Assert.Equal(incoming, ConstrainedMeasure.ActualConstraints(entry));
        Assert.Null(Lookahead.GetSnapshot(entry));

        // A layout manager can also remeasure the entry directly at the same maximum.
        entry.TargetSize = new Size(40, 30);
        entry.Measure(incoming.MaxSize);
        Assert.Equal(incoming.MinSize, entry.DesiredSize);
        entry.Measure(new Size(180, 140));
        Assert.Null(ConstrainedMeasure.ActualConstraints(entry));
        entry.Measure(incoming.MaxSize);
        Assert.Equal(new Size(40, 30), entry.DesiredSize);
        Assert.Equal(incoming.MinSize, ConstrainedMeasure.Measure(entry, incoming));
        Assert.Equal(new Size(40, 30), ConstrainedMeasure.Measure(entry, incoming.MaxSize));
    });

    [Fact]
    public Task RepeatedMeasurementMustStillForwardTheConstraintBridge() => OnUi(() =>
    {
        var probe = new Probe();
        var full = LayoutConstraints.Fixed(new Size(100, 80));
        Assert.Equal(full.MinSize, ConstrainedMeasure.Measure(probe, full));
        probe.Bridge = false;
        probe.InvalidateMeasure();
        Assert.Throws<InvalidOperationException>(() => ConstrainedMeasure.Measure(probe, full));
        Assert.False(probe.IsMeasureValid);
        Assert.Null(ConstrainedMeasure.ActualConstraints(probe));
    });

    [Fact]
    public Task ExceptionsAndMissingBridge_DoNotLeaveValidCacheOrLeakedConstraints() => OnUi(() =>
    {
        var probe = new Probe { Throw = true };
        var constraints = LayoutConstraints.Fixed(new Size(100, 80));
        Assert.Throws<InvalidOperationException>(() => ConstrainedMeasure.Measure(probe, constraints));
        Assert.False(probe.IsMeasureValid);
        Assert.Null(ConstrainedMeasure.ActualConstraints(probe));
        probe.Throw = false;
        Assert.Equal(constraints.MaxSize, ConstrainedMeasure.Measure(probe, constraints));
        Assert.Equal(2, probe.ActualMeasures);
        var broken = new Probe { Bridge = false };
        Assert.Throws<InvalidOperationException>(() => ConstrainedMeasure.Measure(broken, constraints));
        Assert.False(broken.IsMeasureValid);
        Assert.Null(ConstrainedMeasure.ActualConstraints(broken));
    });

    [Fact]
    public Task HiddenAndNonFiniteMeasurement_DoNotInventValidGeometry() => OnUi(() =>
    {
        var constraints = LayoutConstraints.Fixed(new Size(100, 80));
        var probe = new Probe { IsVisible = false };
        Assert.Equal(default, ConstrainedMeasure.Measure(probe, constraints));
        var root = new LookaheadRoot { Child = probe };
        Assert.Equal(default, new LookaheadLayoutBuilder(root.Context).Measure(probe, constraints));
        probe.IsVisible = true;
        probe.Natural = new Size(double.PositiveInfinity, 10);
        Assert.Throws<InvalidOperationException>(() => ConstrainedMeasure.Measure(probe, constraints));
        Assert.Throws<InvalidOperationException>(() => new LookaheadLayoutBuilder(root.Context).Measure(probe, constraints));
        probe.Natural = new Size(20, 10);
        Assert.Equal(constraints.MaxSize, ConstrainedMeasure.Measure(probe, constraints));
    });

    [Fact]
    public Task ActualMinimumSamples_DoNotDirtyTargetSnapshot() => OnUi(() =>
    {
        var probe = new Probe();
        var target = new LayoutConstraints(200, 300, 140, 200);
        var host = new ConstraintHost { Child = probe, Constraints = target };
        using var f = new Fixture(host);
        var snapshot = f.Root.Snapshot!;
        var predictions = probe.TargetMeasures;
        host.SetApproach(new LayoutConstraints(100, 300, 80, 200)); f.Layout();
        Assert.Equal(new Size(100, 80), probe.DesiredSize);
        host.SetApproach(new LayoutConstraints(150, 300, 100, 200)); f.Layout();
        Assert.Equal(new Size(150, 100), probe.DesiredSize);
        Assert.Same(snapshot, f.Root.Snapshot);
        Assert.Equal(predictions, probe.TargetMeasures);
        Assert.Equal(target, snapshot.Results[probe].Constraints);
        host.SetApproach(target); f.Layout();
        Assert.Equal(snapshot.Results[probe].Bounds, f.Actual(probe));
    });

    [Fact]
    public Task DirectFrameworkRemeasureFailureAndArrangeFailure_LeaveInvalidCaches() => OnUi(() =>
    {
        var probe = new Probe();
        var constraints = LayoutConstraints.Fixed(new Size(100, 80));
        ConstrainedMeasure.Measure(probe, constraints);
        probe.Throw = true;
        probe.InvalidateMeasure();
        Assert.Throws<InvalidOperationException>(() => probe.Measure(constraints.MaxSize));
        Assert.False(probe.IsMeasureValid);
        probe.Throw = false;
        ConstrainedMeasure.Measure(probe, constraints);
        probe.Arrange(new Rect(constraints.MaxSize));
        probe.BadArrange = true;
        probe.InvalidateArrange();
        Assert.Throws<InvalidOperationException>(() => probe.Arrange(new Rect(constraints.MaxSize)));
        Assert.False(probe.IsArrangeValid);
        probe.BadArrange = false;
        probe.Arrange(new Rect(constraints.MaxSize));
        Assert.Equal(constraints.MaxSize, probe.Bounds.Size);
    });
}
