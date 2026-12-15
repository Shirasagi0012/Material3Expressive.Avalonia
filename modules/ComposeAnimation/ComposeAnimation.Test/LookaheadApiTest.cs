using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace ComposeAnimation.Test;

public class LookaheadApiTest
{
    [Fact]
    public Task EarlierMarkupAndReadersShareTheExplicitRootAndPropertyStore() => OnUi(() =>
    {
        var box = AvaloniaRuntimeXamlLoader.Parse<LookaheadBox>("""
            <ca:LookaheadBox xmlns="https://github.com/avaloniaui"
                xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"
                Name="Scene" PropagateMinConstraints="False">
                <ca:AnimatedBounds ReferenceScope="{Binding #Scene}" TargetSize="80,45">
                    <ca:LookaheadTextBlock Text="ABC"/>
                </ca:AnimatedBounds>
            </ca:LookaheadBox>
            """);
        var card = Assert.IsType<AnimatedBounds>(Assert.Single(box.Children));
        using var host = new Fixture(box);
        // Source binds an inherited field, old binaries require a declaration here.
        var legacyField = typeof(LookaheadBox).GetField(nameof(LookaheadBox.PropagateMinConstraintsProperty));
        Assert.Equal(typeof(LookaheadBox), legacyField?.DeclaringType);
        Assert.Same(ConstraintBox.PropagateMinConstraintsProperty, legacyField!.GetValue(null));
        Assert.Same(AnimatedBounds.ReferenceElementProperty, AnimatedBounds.ReferenceScopeProperty);
        Assert.Same(box, card.ReferenceElement);
        Assert.Same(box, card.ReferenceScope);
        var snapshot = host.Root.Snapshot!;
        Assert.Same(host.Root, snapshot.Entry);
        Assert.Same(host.Root, snapshot.CoordinateReference);
        Assert.Same(snapshot.Results[box], LookaheadRoot.TargetFor(box));
        Assert.Equal(new Size(200, 160), snapshot.Results[box].MeasureConstraints);
        host.Root.InvalidateApproachPlacement();
        host.Layout();
        Assert.Same(snapshot, host.Root.Snapshot);
        host.Root.InvalidateTargetLayout();
        Assert.Null(LookaheadRoot.TargetFor(card));
    });

    [Fact]
    public Task EarlierBoxNameDoesNotCreateAnImplicitPrediction() => OnUi(() =>
    {
        var child = new LookaheadTextBlock { Text = "Native only" };
        var box = new LookaheadBox { Children = { child }, PropagateMinConstraints = true };
        var slot = LayoutConstraints.Fixed(new Size(132, 65));
        Assert.Equal(slot.MaxSize, ConstrainedMeasure.Measure(box, slot));
        Assert.Equal(slot, ConstrainedMeasure.ActualConstraints(child));
        Assert.Null(Lookahead.GetSnapshot(child));
        Assert.Null(LookaheadRoot.TargetFor(box));
    });


    [Fact]
    public void BuilderSnapshot_UsesExplicitRootAndSuppliedVersion()
    {
        var child = new Border { Width = 20, Height = 10 };
        var root = new LookaheadRoot { Child = child };
        var viewport = new Size(100, 80);
        var builder = new LookaheadLayoutBuilder(root.Context);
        builder.MeasureChild(child, LayoutConstraints.AtMost(viewport));
        builder.Place(child, new Rect(4, 6, 100, 80));

        var snapshot = builder.Build(7, viewport);

        Assert.Same(root, snapshot.Root);
        Assert.Same(child, snapshot.Root.Child);
        Assert.Equal(7, snapshot.Version);
        Assert.Equal(viewport, snapshot.Viewport);
        Assert.Equal(new Rect(4, 6, 100, 80), snapshot.Results[child].Slot);
        Assert.False(snapshot.Results.ContainsKey(root));
    }

    [Fact]
    public Task Snapshot_IsExposedOnlyForTheRootAndCommittedMembers() => OnUi(() =>
    {
        var member = new Border { Width = 30, Height = 20 };
        var ordinary = new Grid { Children = { new Border { Width = 10, Height = 10 } } };
        var boundary = new LookaheadBoundary { Child = ordinary };
        var inheritedNonMember = new TextBlock { Text = "opaque content" };
        var opaqueMember = new Border { Width = 80, Height = 30, Child = inheritedNonMember };
        using var fixture = new Fixture(new ConstraintBox { Children = { member, boundary, opaqueMember } });

        Assert.Same(fixture.Root.Snapshot, Lookahead.GetSnapshot(fixture.Root));
        Assert.Same(fixture.Root.Snapshot, Lookahead.GetSnapshot(member));
        Assert.Same(fixture.Root.Snapshot!.Results[member], Lookahead.TargetFor(member));
        Assert.Null(Lookahead.TargetFor(fixture.Root));
        Assert.Null(Lookahead.GetSnapshot(ordinary));
        Assert.Null(Lookahead.GetSnapshot(ordinary.Children[0]));
        Assert.Same(fixture.Root.Snapshot, Lookahead.GetSnapshot(opaqueMember));
        Assert.Null(Lookahead.GetSnapshot(inheritedNonMember));
        Assert.Null(Lookahead.GetSnapshot(new Border()));
        Assert.Same(fixture.Root, fixture.Root.Snapshot!.Root);
        Assert.Same(fixture.Root, Lookahead.GetSnapshot(member)!.Root);
    });

    [Fact]
    public Task CoordinateTryApis_ReturnCommittedGeometryAndRejectUnavailableReferences() => OnUi(() =>
    {
        var first = new Border { Width = 30, Height = 20 };
        var second = new Border { Width = 40, Height = 25 };
        using var fixture = new Fixture(new LookaheadStackPanel
        {
            Spacing = 7,
            Children = { first, second },
            UseLayoutRounding = false
        });

        Assert.True(LookaheadCoordinates.TryGetTargetBounds(second, out var target));
        Assert.True(LookaheadCoordinates.TryGetActualBounds(second, out var actual));
        Assert.Equal(fixture.Root.Snapshot!.Results[second].Bounds, target);
        Assert.Equal(target, actual);
        Assert.False(LookaheadCoordinates.TryGetTargetBounds(second, out _, new Border()));
        Assert.False(LookaheadCoordinates.TryGetActualBounds(new Border(), out _));

        Lookahead.InvalidateTargetLayout(second);
        Assert.False(LookaheadCoordinates.TryGetTargetBounds(second, out _));
        Assert.False(LookaheadCoordinates.TryGetActualBounds(second, out _));
    });

    [Fact]
    public Task DirectTargetEvent_ReachesEachProtocolParticipantOncePerCommit_AndQueuesInvalidation() => OnUi(() =>
    {
        var text = new LookaheadTextBlock { Text = "event" };
        var opaque = new Border { Width = 20, Height = 10 };
        var box = new ConstraintBox { Children = { text, opaque } };
        var boxVersions = new List<long>();
        var textVersions = new List<long>();
        var opaqueEvents = 0;
        var invalidateDuringNextEvent = false;
        var sawDirtyQuery = false;
        var sawReentryRejection = false;
        EventHandler<LookaheadTargetLayoutEventArgs> boxHandler = (sender, args) =>
        {
            Assert.Same(box, sender);
            boxVersions.Add(args.Snapshot.Version);
            if (!invalidateDuringNextEvent) return;
            invalidateDuringNextEvent = false;
            Lookahead.InvalidateTargetLayout(box);
            sawDirtyQuery = Lookahead.GetSnapshot(box) is null;
            sawReentryRejection = Assert.Throws<InvalidOperationException>(() =>
                args.Snapshot.Root.Measure(new Size(200, 160))) is not null;
            text.InvalidateMeasure();
            Assert.Throws<InvalidOperationException>(() => text.Measure(new Size(100, 60)));
            Assert.Throws<InvalidOperationException>(() =>
                ConstrainedMeasure.Measure(text, LayoutConstraints.Fixed(new Size(100, 60))));
        };
        EventHandler<LookaheadTargetLayoutEventArgs> textHandler = (sender, args) =>
        {
            Assert.Same(text, sender);
            textVersions.Add(args.Snapshot.Version);
        };
        EventHandler<LookaheadTargetLayoutEventArgs> opaqueHandler = (_, _) => opaqueEvents++;
        Lookahead.AddTargetLayoutUpdatedHandler(box, boxHandler);
        Lookahead.AddTargetLayoutUpdatedHandler(text, textHandler);
        Lookahead.AddTargetLayoutUpdatedHandler(opaque, opaqueHandler);
        using var fixture = new Fixture(box);
        boxVersions.Clear();
        textVersions.Clear();
        opaqueEvents = 0;

        invalidateDuringNextEvent = true;
        Lookahead.InvalidateTargetLayout(box);
        fixture.Layout();
        fixture.Layout();

        Assert.True(sawDirtyQuery);
        Assert.True(sawReentryRejection);
        Assert.NotEmpty(boxVersions);
        Assert.Equal(boxVersions, textVersions);
        Assert.Equal(boxVersions.Count, boxVersions.Distinct().Count());
        Assert.Equal(0, opaqueEvents);
        Assert.NotNull(Lookahead.GetSnapshot(box));

        Lookahead.RemoveTargetLayoutUpdatedHandler(box, boxHandler);
        Lookahead.RemoveTargetLayoutUpdatedHandler(text, textHandler);
        Lookahead.RemoveTargetLayoutUpdatedHandler(opaque, opaqueHandler);
    });

    [Fact]
    public Task ExplicitSnapshot_UsesRootCoordinatesEvenInsideANativeParent() => OnUi(() =>
    {
        var card = new AnimatedBounds
        {
            TargetSize = new Size(90, 50),
            Child = new LookaheadTextBlock { Text = "nested" },
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            UseLayoutRounding = false
        };
        var root = new LookaheadRoot { Width = 200, Height = 100, Child = card };
        var parent = new Grid { Width = 240, Height = 160, Children = { root } };
        using var fixture = new WindowFixture(parent);

        Assert.Equal(new Point(20, 30), root.Bounds.TopLeft);
        var snapshot = Assert.IsType<LookaheadLayoutSnapshot>(Lookahead.GetSnapshot(card));
        Assert.Same(root, snapshot.Root);
        Assert.Same(card, snapshot.Root.Child);
        Assert.Null(Lookahead.GetSnapshot(parent));
        Assert.True(LookaheadCoordinates.TryGetTargetBounds(card, out var target));
        Assert.Equal(new Rect(0, 0, 90, 50), target);
        Assert.Equal(snapshot.Results[card].Bounds, target);
    });

    [Fact]
    public Task DirtyTarget_IsNotPublishedByTheFacade() => OnUi(() =>
    {
        var member = new Border { Width = 30, Height = 20 };
        using var fixture = new Fixture(new ConstraintBox { Children = { member } });
        var previous = fixture.Root.Snapshot!;

        Lookahead.InvalidateTargetLayout(member);
        Lookahead.InvalidateTargetLayout(member); // Membership remains valid while the target is dirty.

        Assert.Null(Lookahead.GetSnapshot(fixture.Root));
        Assert.Null(Lookahead.GetSnapshot(member));
        Assert.Null(Lookahead.TargetFor(member));
        fixture.Layout();
        Assert.NotNull(Lookahead.GetSnapshot(member));
        Assert.True(fixture.Root.Snapshot!.Version > previous.Version);
    });

    [Fact]
    public Task ApproachInvalidation_PreservesTheCommittedTarget() => OnUi(() =>
    {
        var member = new Probe { Width = 30, Height = 20 };
        using var fixture = new Fixture(new ConstraintBox { Children = { member } });
        var target = fixture.Root.Snapshot!;

        Lookahead.InvalidateApproachArrange(member);
        Assert.Same(target, Lookahead.GetSnapshot(member));
        Assert.False(fixture.Root.IsArrangeValid);
        fixture.Layout();
        Assert.Same(target, fixture.Root.Snapshot);

        Lookahead.InvalidateApproachMeasure(member);
        Assert.Same(target, Lookahead.GetSnapshot(member));
        Assert.False(member.IsMeasureValid);
        Assert.False(fixture.Root.IsArrangeValid);
        fixture.Layout();
        Assert.Same(target, fixture.Root.Snapshot);
    });

    [Fact]
    public Task MoveContent_UsesTheOwningDomainAndInvalidatesItsTarget() => OnUi(() =>
    {
        var member = new Border { Width = 30, Height = 20 };
        var first = new ConstraintBox { Children = { member } };
        var second = new ConstraintBox();
        using var fixture = new Fixture(new ConstraintBox { Children = { first, second } });

        Lookahead.MoveContent(member, () =>
        {
            first.Children.Remove(member);
            second.Children.Add(member);
        });

        Assert.Null(Lookahead.GetSnapshot(member));
        fixture.Layout();
        Assert.Same(fixture.Root.Snapshot, Lookahead.GetSnapshot(member));
        Assert.Same(second, member.Parent);
    });

    [Fact]
    public Task MutationApis_RejectControlsThatAreNotCommittedMembers() => OnUi(() =>
    {
        var ordinary = new Grid { Children = { new Border { Width = 10, Height = 10 } } };
        var boundary = new LookaheadBoundary { Child = ordinary };
        var inheritedNonMember = new TextBlock { Text = "opaque content" };
        var opaqueMember = new Border { Width = 80, Height = 30, Child = inheritedNonMember };
        using var fixture = new Fixture(new ConstraintBox { Children = { boundary, opaqueMember } });
        var outside = new Border();

        Assert.Throws<InvalidOperationException>(() => Lookahead.InvalidateTargetLayout(outside));
        Assert.Throws<InvalidOperationException>(() => Lookahead.InvalidateTargetLayout(inheritedNonMember));
        Assert.Throws<InvalidOperationException>(() => Lookahead.InvalidateApproachMeasure(ordinary));
        Assert.Throws<InvalidOperationException>(() => Lookahead.InvalidateApproachArrange(ordinary));
        Assert.Throws<InvalidOperationException>(() => Lookahead.MoveContent(ordinary, () => { }));
        Assert.Throws<InvalidOperationException>(() => Lookahead.MoveContent(fixture.Root, () => { }));
    });

    private sealed class Fixture : IDisposable
    {
        internal LookaheadRoot Root { get; }
        private Window Window { get; }

        internal Fixture(Control content)
        {
            Root = new LookaheadRoot
            {
                Width = 200,
                Height = 160,
                Child = content,
                UseLayoutRounding = false
            };
            Window = new AnimationTestWindow() { Width = 300, Height = 240, Content = Root };
            Window.Show();
            Layout();
        }

        internal void Layout()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        public void Dispose() => Window.Close();
    }

    private sealed class WindowFixture : IDisposable
    {
        private readonly Window _window;

        internal WindowFixture(Control content)
        {
            _window = new AnimationTestWindow() { Width = 300, Height = 220, Content = content };
            _window.Show();
            Dispatcher.UIThread.RunJobs();
            _window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            _window.UpdateLayout();
        }

        public void Dispose() => _window.Close();
    }

    private sealed class Probe : Control
    {
        protected override Size MeasureOverride(Size availableSize) => availableSize;
        protected override Size ArrangeOverride(Size finalSize) => finalSize;
    }
}
