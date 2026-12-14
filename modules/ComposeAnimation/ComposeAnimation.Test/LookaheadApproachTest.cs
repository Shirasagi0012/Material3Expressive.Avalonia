using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace ComposeAnimation.Test;

public sealed class LookaheadApproachTest
{
    // A component owns two panes. Its target depends on the children's weights.
    // Live content can still be revealing the first pane from the left edge.
    private sealed class Split : LookaheadPanel
    {
        internal static readonly AttachedProperty<int> WeightProperty =
            AvaloniaProperty.RegisterAttached<Split, Control, int>("Weight", 1);

        static Split()
        {
            AffectsParentMeasure<Split>(WeightProperty);
        }

        protected override IEnumerable<AvaloniaProperty> LookaheadChildProperties => [WeightProperty];

        internal double Progress { get; set; } = 1;
        internal LookaheadLayoutResult? Destination { get; private set; }
        internal Rect? FarPane { get; private set; }
        internal LookaheadMeasureContext? LastApproach { get; private set; }
        internal LayoutConstraints LastRequest { get; private set; }

        protected override LookaheadMeasureResult MeasureLayout(
            LookaheadMeasureContext context, LayoutConstraints constraints)
        {
            Assert.Null(context.Target);
            Assert.Null(context.TargetBounds(Children[1]));
            var left = Children[0].GetValue(WeightProperty);
            var right = Children[1].GetValue(WeightProperty);
            var divider = constraints.MaxWidth * left / (left + right);
            return Layout(context, constraints.MaxSize, divider);
        }

        protected override LookaheadMeasureResult MeasureApproach(
            LookaheadMeasureContext context, LayoutConstraints constraints)
        {
            Destination = context.Target;
            LastApproach = context;
            LastRequest = constraints;
            FarPane = context.TargetBounds(Children[1]);
            Assert.True(context.TryGetTarget(Children[1], out var far));
            Assert.Equal(far.Bounds.X - Destination!.Bounds.X, FarPane!.Value.X);
            Assert.Null(context.TargetBounds(this));
            Assert.Equal(FarPane.Value.Left, Assert.IsType<double>(Destination.LayoutData));
            return Layout(context, constraints.MaxSize, FarPane.Value.Left * Progress);
        }

        private LookaheadMeasureResult Layout(LookaheadMeasureContext context, Size size, double divider)
        {
            var near = context.Measure(Children[0], LayoutConstraints.Fixed(new Size(divider, size.Height)));
            var far = context.Measure(Children[1], LayoutConstraints.Fixed(new Size(size.Width - divider, size.Height)));
            return context.Layout(size, placement =>
            {
                placement.Arrange(near, new Rect(near.DesiredSize));
                placement.Arrange(far, new Rect(new Point(divider, 0), far.DesiredSize));
            }, layoutData: divider);
        }
    }

    private static Split CreateSplit()
    {
        var first = new ConstraintBox { UseLayoutRounding = false };
        var second = new ConstraintBox { UseLayoutRounding = false };
        second.SetValue(Split.WeightProperty, 2);
        return new Split
        {
            Children = { first, second },
            UseLayoutRounding = false
        };
    }

    [Fact]
    public Task NativePolicy_UsesTheSameGeometryWithNoPredictivePass() => OnUi(() =>
    {
        var split = CreateSplit();
        split.Progress = .2;
        split.Measure(new Size(300, 120));
        split.Arrange(new Rect(21, 34, 300, 120));

        Assert.Equal(new Rect(100, 0, 200, 120), split.Children[1].Bounds);

        split.Children[1].SetValue(Split.WeightProperty, 1);
        split.Measure(new Size(300, 120));
        split.Arrange(new Rect(21, 34, 300, 120));
        Assert.Equal(new Rect(150, 0, 150, 120), split.Children[1].Bounds);
        Assert.Null(split.LastApproach);
        Assert.Null(Lookahead.GetSnapshot(split));
    });

    [Fact]
    public Task Approach_UsesOwnerRelativeChildGeometryAndNeverPublishesSamples() => OnUi(() =>
    {
        var split = CreateSplit();
        split.Progress = .5;
        split.Margin = new Thickness(17, 11, 0, 0);
        var root = new LookaheadRoot { Width = 317, Height = 131, Child = split, UseLayoutRounding = false };
        using var scope = new Mounted(root);
        var snapshot = Assert.IsType<LookaheadLayoutSnapshot>(root.Snapshot);
        Assert.Same(snapshot.Results[split], split.Destination);
        Assert.Equal(new Rect(117, 11, 200, 120), snapshot.Results[split.Children[1]].Bounds);
        Assert.Equal(new Rect(100, 0, 200, 120), split.FarPane);
        Assert.Equal(new Rect(50, 0, 250, 120), split.Children[1].Bounds);
        Assert.Null(split.LastApproach!.Target);
        Assert.Null(split.LastApproach.TargetBounds(split.Children[0]));

        split.Progress = .8;
        Lookahead.InvalidateApproachMeasure(split);
        scope.Layout();

        Assert.Equal(new Rect(80, 0, 220, 120), split.Children[1].Bounds);
        Assert.Same(snapshot, root.Snapshot);
        Assert.Equal(100d, snapshot.Results[split].LayoutData);
    });

    [Fact]
    public Task ActualViewportAtArrangement_DrivesTheTargetAndLiveLayout() => OnUi(() =>
    {
        var split = CreateSplit();
        var root = new LookaheadRoot { Child = split, UseLayoutRounding = false };
        root.Measure(new Size(400, 180));
        var initial = root.Snapshot!;
        root.Arrange(new Rect(11, 13, 240, 120));

        var final = root.Snapshot!;
        Assert.True(final.Version > initial.Version);
        Assert.Equal(new Size(240, 120), final.Viewport);
        Assert.Equal(LayoutConstraints.AtMost(final.Viewport), split.LastRequest);
        Assert.Same(final.Results[split], split.Destination);
        Assert.Equal(new Rect(80, 0, 160, 120), split.Children[1].Bounds);
        Assert.Equal(split.Children[1].Bounds, final.Results[split.Children[1]].Bounds);

        root.InvalidateMeasure();
        root.Measure(new Size(400, 180));
        root.Arrange(new Rect(11, 13, 240, 120));
        Assert.True(root.IsMeasureValid);
        Assert.True(root.IsArrangeValid);
        Assert.Same(final, root.Snapshot);
    });

    [Fact]
    public Task ParentReadingAChildWeight_RebuildsForThatEdgeAndDropsRemovedInputs() => OnUi(() =>
    {
        var split = CreateSplit();
        var first = (ConstraintBox)split.Children[0];
        var descendant = new Border { Width = 20, Height = 10 };
        first.Children.Add(descendant);
        var root = new LookaheadRoot { Width = 300, Height = 120, Child = split };
        using var scope = new Mounted(root);
        var initial = root.Snapshot!;
        Assert.Equal(100, initial.Results[first].Bounds.Width);

        descendant.SetValue(Split.WeightProperty, 5);
        scope.Layout();
        Assert.Same(initial, root.Snapshot);

        first.SetValue(Split.WeightProperty, 2);
        Assert.Null(Lookahead.GetSnapshot(split));
        scope.Layout();
        var updated = root.Snapshot!;
        Assert.True(updated.Version > initial.Version);
        Assert.Equal(150, updated.Results[first].Bounds.Width);
        Assert.Equal(150, split.Children[1].Bounds.Left);
        Assert.Equal(100, initial.Results[first].Bounds.Width);

        var replacement = new ConstraintBox();
        split.Children[0] = replacement;
        scope.Layout();
        var replaced = root.Snapshot!;
        Assert.Equal(100, replaced.Results[replacement].Bounds.Width);
        Assert.DoesNotContain(first, replaced.Results.Keys);
        first.SetValue(Split.WeightProperty, 4);
        scope.Layout();
        Assert.Same(replaced, root.Snapshot);
        replacement.SetValue(Split.WeightProperty, 4);
        scope.Layout();
        Assert.Equal(200, split.Children[1].Bounds.Left);
    });

    private sealed class Mounted : IDisposable
    {
        private readonly Window _window;

        internal Mounted(LookaheadRoot root)
        {
            _window = new AnimationTestWindow { Width = 400, Height = 240, Content = root };
            _window.Show();
            Layout();
        }

        internal void Layout()
        {
            Dispatcher.UIThread.RunJobs();
            _window.UpdateLayout();
        }

        public void Dispose() => _window.Close();
    }
}
