using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class PaneExpansionTests
{
    [AvaloniaFact]
    public void TwoPaneSizingOverridesHingesAndCollapsesAtEitherEnd()
    {
        var list = new Border();
        var detail = new Border();
        var state = new PaneExpansionState();
        var handle = new Border { Width = 4, Height = 30 };
        var layout = new ListDetailPaneScaffold
        {
            ListPane = list, DetailPane = detail, PaneExpansionState = state, PaneExpansionDragHandle = handle,
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 15,
                ExcludedBounds = [new Rect(70, 0, 1, 100)] }
        };
        void Arrange()
        {
            layout.Measure(new Size(300, 100));
            layout.Arrange(new Rect(0, 0, 300, 100));
        }
        state.SetFirstPaneWidth(101);
        Assert.True(state.IsUnspecified); // The pixel width is coerced only after the first measurement.
        Arrange();
        Assert.Equal(101, list.Bounds.Width);
        Assert.Equal(184, detail.Bounds.Width);
        state.SetFirstPaneProportion(.5f);
        Arrange();
        Assert.Equal(142, list.Bounds.Width);
        Assert.Equal(143, detail.Bounds.Width);
        state.SetFirstPaneWidth(-5);
        Arrange();
        Assert.False(list.IsEffectivelyVisible);
        Assert.Equal(300, detail.Bounds.Width);
        Assert.Equal(5, ((Control)handle.Parent!).Bounds.X);
        state.SetFirstPaneWidth(285);
        Arrange();
        Assert.False(detail.IsEffectivelyVisible);
        Assert.Equal(300, list.Bounds.Width);
        state.Clear();
        Arrange();
        Assert.Equal(70, list.Bounds.Width);
        Assert.Equal(215, detail.Bounds.Width);
        layout.Directive = layout.Directive with { MaxHorizontalPartitions = 1 };
        Arrange();
        Assert.False(handle.IsEffectivelyVisible);
        Assert.Throws<ArgumentOutOfRangeException>(() => state.SetFirstPaneProportion(float.NaN));
    }

    [AvaloniaFact]
    public async Task AnchorFollowsLogicalStartAcrossResizeAndDirectionChanges()
    {
        var start = PaneExpansionAnchor.FromStart(80);
        var end = PaneExpansionAnchor.FromEnd(40);
        var state = new PaneExpansionState([end, start]);
        await state.AnimateToAsync(start); // Set before attachment; the first measurement resolves it.
        var list = new Border();
        var detail = new Border();
        var layout = new ListDetailPaneScaffold { ListPane = list, DetailPane = detail, PaneExpansionState = state,
            PaneExpansionDragHandle = new Border { Width = 4, Height = 10 },
            Directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 12 } };
        void Arrange(double width)
        {
            layout.Measure(new Size(width, 100));
            layout.Arrange(new Rect(0, 0, width, 100));
        }
        Arrange(300);
        Assert.Equal(74, list.Bounds.Width);
        Assert.Equal(end, state.NextAnchor);
        layout.FlowDirection = FlowDirection.RightToLeft;
        Arrange(360);
        Assert.Equal(74, list.Bounds.Width);
        Assert.Equal(274, detail.Bounds.Width);
        Assert.Equal(end, state.NextAnchor); // Wrap to the first input anchor.
        state.Clear();
        Assert.Equal(start, state.CurrentAnchor);
        Arrange(400);
        Assert.Equal(74, list.Bounds.Width);
        await Assert.ThrowsAsync<ArgumentException>(() => state.AnimateToAsync(new PaneExpansionAnchor.Proportion(.4f)));
        state.SetFirstPaneWidth(40);
        Arrange(400);
        Assert.Null(state.CurrentAnchor);
        Assert.Equal(40, detail.Bounds.Width);
    }
}
