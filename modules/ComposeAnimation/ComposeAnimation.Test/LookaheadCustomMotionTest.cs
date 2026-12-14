using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace ComposeAnimation.Test;

public sealed class LookaheadCustomMotionTest
{
    private sealed class Pane : LookaheadControl, ILookaheadApproach
    {
        internal BoundsMotion Motion { get; }
        internal Exception? MeasureFailure { get; set; }
        internal Exception? PlacementFailure { get; set; }
        internal Exception? ResetFailure { get; set; }

        internal Pane()
        {
            Width = 40;
            Height = 20;
            Motion = new BoundsMotion(this, InvalidateMeasure);
        }

        protected override LookaheadMeasureResult MeasureLayout(
            LookaheadMeasureContext context, LayoutConstraints constraints) =>
            context.Layout(constraints.MaxSize);

        protected override LookaheadMeasureResult MeasureApproach(
            LookaheadMeasureContext context, LayoutConstraints constraints)
        {
            if (context.Target is { } target)
            {
                Motion.Approach(target.Bounds, MotionSlotFixture.Linear());
            }
            if (MeasureFailure is { } measure)
            {
                MeasureFailure = null;
                throw measure;
            }
            if (PlacementFailure is { } placement)
            {
                PlacementFailure = null;
                return context.Layout(constraints.MaxSize, _ => throw placement);
            }
            return MeasureLayout(context, constraints);
        }

        public void ResetApproach()
        {
            Motion.Reset();
            if (ResetFailure is { } error)
            {
                ResetFailure = null;
                throw error;
            }
        }
    }

    // A panel can measure alternatives, or keep a visual mounted outside prediction.
    private sealed class Board : LookaheadPanel
    {
        internal bool IncludePanes { get; set; } = true;
        internal bool PlacePanes { get; set; } = true;
        internal Rect? ApproachSlot { get; private set; }
        protected override IEnumerable<Control> LookaheadChildren => IncludePanes ? Children : [];

        protected override LookaheadMeasureResult MeasureLayout(
            LookaheadMeasureContext context, LayoutConstraints constraints)
        {
            var panes = new List<(LookaheadPlaceable Pane, Rect Slot)>();
            foreach (var pane in LookaheadChildren)
            {
                var slot = new Rect(31, 27, 151, 58);
                if (context.Phase == LookaheadLayoutPhase.Approach)
                {
                    ApproachSlot = context.TargetSlot(pane);
                    slot = ApproachSlot ?? slot;
                }
                panes.Add((context.Measure(pane, LayoutConstraints.AtMost(slot.Size)), slot));
            }
            return context.Layout(constraints.MaxSize, placement =>
            {
                if (PlacePanes)
                {
                    foreach (var (pane, slot) in panes)
                    {
                        placement.Arrange(pane, slot);
                    }
                }
            });
        }
    }

    [Fact]
    public Task ReusingTheLocalTargetSlotAppliesMarginAndAlignmentOnce() => OnUi(() =>
    {
        var pane = new Pane
        {
            Width = 44,
            Margin = new Thickness(7, 5, 13, 9),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        var board = new Board { Margin = new Thickness(17, 11, 0, 0), Children = { pane } };
        var root = new LookaheadRoot { Child = board };
        using var scene = new MotionSlotFixture(root);

        var target = root.Snapshot!.Results[pane];
        Assert.Equal(new Rect(48, 38, 151, 58), target.Slot);
        Assert.Equal(new Rect(31, 27, 151, 58), board.ApproachSlot);
        Assert.Equal(new Rect(142, 55, 44, 20), target.Bounds);
        Assert.Equal(new Rect(125, 44, 44, 20), pane.Bounds);
        Assert.Equal(target.Bounds, scene.Actual(pane));
        scene.AssertIdle();
    });

    [Fact]
    public Task LaterRootListenersReceiveTheCommittedSnapshotEvenAfterInvalidation() => OnUi(() =>
    {
        var pane = new Pane();
        var root = new LookaheadRoot { Child = pane };
        LookaheadLayoutSnapshot? first = null;
        LookaheadLayoutSnapshot? second = null;
        root.TargetLayoutUpdated += (_, args) =>
        {
            first = args.Snapshot;
            root.InvalidateTargetLayout();
        };
        root.TargetLayoutUpdated += (_, args) =>
        {
            Assert.Null(root.Snapshot);
            second = args.Snapshot;
        };

        root.Measure(new Size(320, 120));
        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.Equal(40, second!.Results[pane].Bounds.Width);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RetiringTheRootDuringPublicationStopsParticipantNotifications(bool detach) => OnUi(() =>
    {
        var pane = new Pane();
        var root = new LookaheadRoot { Child = pane };
        var host = new Grid { Children = { root } };
        using var scene = new MotionSlotFixture(host);
        StartMotion(scene, pane);
        var received = new List<LookaheadLayoutSnapshot>();
        Lookahead.AddTargetLayoutUpdatedHandler(pane, (_, args) => received.Add(args.Snapshot));
        LookaheadLayoutSnapshot? retired = null;
        root.TargetLayoutUpdated += (_, args) =>
        {
            retired = args.Snapshot;
            if (detach)
            {
                host.Children.Remove(root);
            }
            else
            {
                root.IsVisible = false;
            }
        };

        root.InvalidateTargetLayout();
        root.Measure(root.Bounds.Size);
        Assert.NotNull(retired);
        Assert.Empty(received);
        Assert.Null(root.Snapshot);
        Assert.Null(pane.Motion.Value);
        scene.AssertIdle();
    });

    [Fact]
    public Task RemovingOnePaneDuringPublicationStillNotifiesItsMountedSibling() => OnUi(() =>
    {
        var removed = new Pane();
        var remaining = new Pane();
        var board = new Board { Children = { removed, remaining } };
        var root = new LookaheadRoot { Child = board };
        using var scene = new MotionSlotFixture(root);
        var stale = new List<LookaheadLayoutSnapshot>();
        var received = new List<LookaheadLayoutSnapshot>();
        Lookahead.AddTargetLayoutUpdatedHandler(removed, (_, args) => stale.Add(args.Snapshot));
        Lookahead.AddTargetLayoutUpdatedHandler(remaining, (_, args) => received.Add(args.Snapshot));
        LookaheadLayoutSnapshot? published = null;
        root.TargetLayoutUpdated += (_, args) =>
        {
            if (published is null)
            {
                published = args.Snapshot;
                board.Children.Remove(removed);
            }
        };

        root.InvalidateTargetLayout();
        root.Measure(root.Bounds.Size);
        Assert.NotNull(published);
        Assert.Empty(stale);
        Assert.Same(published, Assert.Single(received));
        scene.Layout();
        Assert.DoesNotContain(removed, root.Snapshot!.Results.Keys);
        Assert.Same(root.Snapshot, received.Last());
        scene.AssertIdle();
    });

    public enum Retirement
    {
        Hidden,
        Unplaced,
        Excluded
    }

    [Theory]
    [InlineData(Retirement.Hidden)]
    [InlineData(Retirement.Unplaced)]
    [InlineData(Retirement.Excluded)]
    public Task LosingATargetStopsMotionWithoutDetachingTheVisual(Retirement reason) => OnUi(() =>
    {
        var pane = new Pane();
        var board = new Board { Children = { pane } };
        var root = new LookaheadRoot { Child = board };
        using var scene = new MotionSlotFixture(root);
        StartMotion(scene, pane);

        pane.IsVisible = reason != Retirement.Hidden;
        board.PlacePanes = reason != Retirement.Unplaced;
        board.IncludePanes = reason != Retirement.Excluded;
        root.InvalidateTargetLayout();
        scene.Layout();
        Assert.True(pane.IsAttachedToVisualTree());
        Assert.Null(pane.Motion.Value);
        Assert.False(pane.Motion.IsRunning);
        scene.AssertIdle();

        pane.IsVisible = true;
        board.PlacePanes = true;
        board.IncludePanes = true;
        root.InvalidateTargetLayout();
        scene.Layout();
        Assert.Equal(120, pane.Motion.Value!.Value.Width);
        scene.AssertIdle();
    });

    [Fact]
    public Task HidingTheRootRetiresMotionBeforeTheNextLayout() => OnUi(() =>
    {
        var pane = new Pane();
        var root = new LookaheadRoot { Child = pane };
        using var scene = new MotionSlotFixture(root);
        StartMotion(scene, pane);
        var prior = root.Snapshot!;

        root.IsVisible = false;
        Assert.Null(root.Snapshot);
        Assert.Null(pane.Motion.Value);
        Assert.False(pane.Motion.IsRunning);
        scene.AssertIdle();

        pane.Width = 96;
        root.IsVisible = true;
        scene.Layout();
        var current = Assert.IsType<LookaheadLayoutSnapshot>(root.Snapshot);
        Assert.True(current.Version > prior.Version);
        Assert.Equal(96, current.Results[pane].Bounds.Width);
        Assert.Equal(current.Results[pane].Bounds, pane.Motion.Value);
        scene.AssertIdle();
    });

    [Fact]
    public Task ADelayedRebuildCannotResetMotionAlreadyOwnedByAnotherRoot() => OnUi(() =>
    {
        var pane = new Pane();
        var source = new LookaheadRoot { Child = pane };
        var destination = new LookaheadRoot();
        using var scene = new MotionSlotFixture(new Grid { Children = { source, destination } });

        source.Child = null;
        destination.Child = pane;
        Layout(destination);
        pane.Width = 120;
        Layout(destination);
        Assert.True(pane.Motion.IsRunning);

        Layout(source);
        Assert.True(pane.Motion.IsRunning);
        scene.Step(16);
        scene.Step(100);
        Assert.Equal(80, pane.Motion.Value!.Value.Width);
        scene.Step(100);
        Assert.Equal(120, pane.Motion.Value!.Value.Width);
        scene.AssertIdle();
    });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public Task LivePolicyFailureRetiresMotionAndAllowsAFreshLayout(bool placement, bool direct) => OnUi(() =>
    {
        var pane = new Pane();
        var root = new LookaheadRoot { Child = pane };
        using var scene = new MotionSlotFixture(root);
        StartMotion(scene, pane);
        var error = new InvalidOperationException("Approach failed");
        if (placement)
        {
            pane.PlacementFailure = error;
        }
        else
        {
            pane.MeasureFailure = error;
        }

        var previous = root.Snapshot!;
        var failure = Assert.Throws<InvalidOperationException>(() =>
        {
            if (direct)
            {
                // A layout manager can revisit this child without entering the root.
                pane.InvalidateMeasure();
                pane.Measure(previous.Viewport);
                pane.Arrange(previous.Results[pane].Slot);
            }
            else
            {
                Lookahead.InvalidateApproachMeasure(pane);
                root.InvalidateMeasure();
                Layout(root);
            }
        });
        Assert.Same(error, failure);
        Assert.Null(root.Snapshot);
        Assert.Null(pane.Motion.Value);
        Assert.False(pane.Motion.IsRunning);
        scene.AssertIdle();

        scene.Layout();
        var recovered = Assert.IsType<LookaheadLayoutSnapshot>(root.Snapshot);
        Assert.Equal(120, recovered.Results[pane].Bounds.Width);
        Assert.Equal(recovered.Results[pane].Bounds, pane.Motion.Value);
        Assert.Equal(recovered.Results[pane].Bounds, scene.Actual(pane));
        scene.AssertIdle();
    });

    [Fact]
    public Task OneFaultyResetCannotLeaveAnotherPaneRunning() => OnUi(() =>
    {
        var first = new Pane();
        var second = new Pane();
        var board = new Board { Children = { first, second } };
        var root = new LookaheadRoot { Child = board };
        using var scene = new MotionSlotFixture(root);
        StartMotion(scene, first, second);

        var error = new InvalidOperationException("Pane cleanup failed");
        first.ResetFailure = error;
        board.PlacePanes = false;
        root.InvalidateTargetLayout();
        var failure = Assert.Throws<AggregateException>(() => root.Measure(new Size(480, 160)));
        Assert.Contains(error, failure.Flatten().InnerExceptions);
        Assert.Null(root.Snapshot);
        Assert.Null(second.Motion.Value);
        Assert.False(second.Motion.IsRunning);
        scene.AssertIdle();
    });

    private static void Layout(LookaheadRoot root)
    {
        var viewport = root.Bounds.Size;
        root.Measure(viewport);
        root.Arrange(new Rect(viewport));
    }

    private static void StartMotion(MotionSlotFixture scene, params Pane[] panes)
    {
        foreach (var pane in panes)
        {
            pane.Width = 120;
        }
        scene.Layout();
        scene.Step(16);
        scene.Step(100);
        foreach (var pane in panes)
        {
            Assert.True(pane.Motion.IsRunning);
            Assert.Equal(80, pane.Motion.Value!.Value.Width);
        }
    }
}
