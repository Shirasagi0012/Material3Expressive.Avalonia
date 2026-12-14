using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Components;
using Xunit;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Tests;

public class PaneResizeTests
{
    [AvaloniaTheory]
    [InlineData(DockedEdge.Top, false, 125)]
    [InlineData(DockedEdge.Bottom, false, 74)]
    [InlineData(DockedEdge.Start, true, 74)]
    [InlineData(DockedEdge.End, true, 125)]
    public void RawDeltasRespectResolvedEdgeAndUsePhysicalPixelTruncation(DockedEdge edge, bool rtl, int expected)
    {
        var state = new DragToResizeState(edge);
        state.DispatchRawDelta(1000);
        Assert.True(float.IsNaN(state.Size));
        var detail = new Border();
        var layout = new ListDetailPaneScaffold { FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            DetailPane = detail, ListPane = new Border(),
            Directive = PaneScaffoldDirective.Default with { DefaultPanePreferredWidth = 100, DefaultPanePreferredHeight = 100 } };
        layout.Value = ThreePaneScaffoldValue.Calculate(layout.Directive,
            ThreePaneAdaptStrategies.ListDetail with { Primary = new PaneAdaptStrategy.Levitate(RelativePoint.Center, DragToResizeState: state) }, Role.Primary);
        var bounds = new Rect(0,0,240,180);
        layout.Measure(bounds.Size);
        layout.Arrange(bounds);
        Assert.Equal(100, state.Size);
        state.DispatchRawDelta(25.6f);
        layout.Arrange(bounds);
        Assert.Equal(expected, state.Horizontal ? detail.Bounds.Width : detail.Bounds.Height);
        Assert.Equal(PaneResizeMode.Dragged, state.CurrentMode);
        state.DispatchRawDelta(expected > 100 ? -300 : 300);
        Assert.Equal(48, state.Size);
        Assert.Equal(PaneResizeMode.Collapsed, state.CurrentMode);
        state.DispatchRawDelta(expected > 100 ? 1000 : -1000);
        Assert.Equal(state.Horizontal ? 240 : 180, state.Size);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HandleCyclesBetweenLimitsAndLastDragWithoutChangingNestedButtonClicks(bool rebuildScope)
    {
        using var clock = new MotionTestClockScope();
        var state = new DragToResizeState(DockedEdge.Bottom, 54, 150);
        var clicks = 0;
        var button = new Button { Content = "Inside" };
        button.Click += (_, _) => clicks++;
        var handle = new Border { Background = Brushes.Black, Height = 20 };
        var pane = new AnimatedPane { Child = button, DragToResizeHandle = handle };
        var layout = new ListDetailPaneScaffold { DetailPane = pane, ListPane = new Border(),
            Directive = PaneScaffoldDirective.Default with { DefaultPanePreferredWidth = 100, DefaultPanePreferredHeight = 100 } };
        layout.Value = ThreePaneScaffoldValue.Calculate(layout.Directive, ThreePaneAdaptStrategies.ListDetail with {
            Primary = new PaneAdaptStrategy.Levitate(RelativePoint.Center, DragToResizeState: state) }, Role.Primary);
        var window = DialogTests.Show(layout);
        try
        {
            await state.CycleAsync();
            Assert.Equal(150, state.Size); // The first click from Default snaps.
            async Task Cycle(float expected)
            {
                var running = state.CycleAsync();
                if (rebuildScope) await AnimationScope.Get(layout).Diagnostics.EndAsync();
                for (var i = 0; i < 50; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); }
                await running;
                Assert.Equal(expected, state.Size);
            }
            state.DispatchRawDelta(23);
            Assert.Equal(127, state.Size);
            await Cycle(150);
            await Cycle(54);
            await Cycle(127);
            var action = pane.GetVisualDescendants().OfType<PaneResizeInput>().Single();
            Assert.True(ControlAutomationPeer.CreatePeerForElement(pane).IsControlElement());
            var layers = pane.GetVisualDescendants().OfType<MaterialSurface>().Where(s => s.TemplatedParent is null).ToArray();
            Assert.Equal(2, layers.Length);
            Assert.All(layers, layer => Assert.False(ControlAutomationPeer.CreatePeerForElement(layer).IsControlElement()));
            var peer = ControlAutomationPeer.CreatePeerForElement(action)!;
            Assert.False(string.IsNullOrWhiteSpace(peer.GetItemStatus()));
            Assert.False(string.IsNullOrWhiteSpace(peer.GetHelpText()));
            var point = button.TranslatePoint(new Rect(button.Bounds.Size).Center, window)!.Value;
            window.MouseMove(point); window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
            Assert.Equal(1, clicks);
            Assert.Equal(127, state.Size);
            pane.DragToResizeHandle = null;
            window.UpdateLayout();
            Assert.Null(handle.Parent);
            Assert.NotNull(button.Parent);
            var whole = pane.GetVisualDescendants().OfType<PaneResizeInput>().Single();
            Assert.True(whole.IsEffectivelyVisible && whole.IsEffectivelyEnabled);
            // In the pinned implementation the first spring frame at the collapsed limit
            // reassigns Collapsed. A fourth click targets the previous drag size again.
            Assert.Equal(PaneResizeMode.Collapsed, state.CurrentMode);
            ControlAutomationPeer.CreatePeerForElement(whole)!.GetProvider<IInvokeProvider>()!.Invoke();
            Assert.Equal(PaneResizeMode.Default, state.CurrentMode);
            for (var i = 0; i < 50; i++) { clock.AdvanceBy(TimeSpan.FromMilliseconds(16)); window.UpdateLayout(); }
            Assert.Equal(127, state.Size);
        }
        finally { window.Close(); }
    }
}
