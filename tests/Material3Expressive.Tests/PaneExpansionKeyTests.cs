using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Material3Expressive.Components;
using Xunit;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Tests;
public class PaneExpansionKeyTests
{
    [AvaloniaFact]
    public void TrackingUsesTheExpandedRolePairIndependentlyOfLayoutDirectionAndHistoryOrder()
    {
        var state = new PaneExpansionState([], trackPanePair: true);
        var directive = PaneScaffoldDirective.Default with { MaxHorizontalPartitions = 2 };
        var detail = new Border();
        var list = new Border();
        var layout = new ListDetailPaneScaffold { DetailPane = detail, ListPane = list, ExtraPane = new Border(),
            PaneExpansionState = state, PaneExpansionDragHandle = new Border { Width = 6 }, Directive = directive };
        var bounds = new Rect(0,0,320,140);
        void Arrange() { layout.Measure(bounds.Size); layout.Arrange(bounds); }
        void Show(Role first, Role second)
        {
            layout.Value = ThreePaneScaffoldValue.Calculate(directive, ThreePaneAdaptStrategies.ListDetail, (Role[])[first,second]);
            Arrange();
        }
        Show(Role.Secondary, Role.Primary);
        Assert.Equal(PaneExpansionStateKey.PrimarySecondary, state.Key);
        state.SetFirstPaneWidth(81);
        Arrange();
        Assert.Equal(81, list.Bounds.Width);
        Show(Role.Tertiary, Role.Primary);
        Assert.Equal(PaneExpansionStateKey.PrimaryTertiary, state.Key);
        Assert.True(state.IsUnspecified);
        state.SetFirstPaneProportion(.7f);
        Show(Role.Primary, Role.Secondary);
        Assert.Equal(81, list.Bounds.Width);
        layout.FlowDirection = FlowDirection.RightToLeft;
        Arrange();
        Assert.Equal(81, detail.Bounds.Width);
        Show(Role.Secondary, Role.Tertiary);
        Assert.Equal(PaneExpansionStateKey.SecondaryTertiary, state.Key);
        Assert.True(state.IsUnspecified);
        layout.Value = new(PaneAdaptedValue.Expanded, PaneAdaptedValue.Expanded, PaneAdaptedValue.Expanded);
        Arrange();
        Assert.Equal(PaneExpansionStateKey.Default, state.Key);
    }

    [AvaloniaFact]
    public async Task SaveIncludesInactiveKeysAndRestoreResolvesMissingAnchorsUsingTheNewList()
    {
        var start = PaneExpansionAnchor.FromStart(30);
        var end = PaneExpansionAnchor.FromEnd(47);
        var state = new PaneExpansionState([start,end], 0);
        state.SelectKey(PaneExpansionStateKey.PrimarySecondary);
        await state.AnimateToAsync(end, cancellationToken: TestContext.Current.CancellationToken);
        state.SelectKey(PaneExpansionStateKey.SecondaryTertiary);
        state.SetFirstPaneProportion(.42f);
        var snapshot = state.Save();
        state.SetFirstPaneProportion(.8f);
        Assert.Equal(.42f, snapshot[PaneExpansionStateKey.SecondaryTertiary].FirstPaneProportion);
        var json = JsonSerializer.Serialize(snapshot);
        snapshot = JsonSerializer.Deserialize<Dictionary<PaneExpansionStateKey, PaneExpansionSettings>>(json)!;
        Assert.Equal(end, snapshot[PaneExpansionStateKey.PrimarySecondary].Anchor);
        var restored = new PaneExpansionState([start], 0);
        restored.Restore(snapshot, PaneExpansionStateKey.PrimarySecondary);
        Assert.Equal(start, restored.CurrentAnchor);
        restored.SelectKey(PaneExpansionStateKey.SecondaryTertiary);
        Assert.Equal(.42f, restored.FirstPaneProportion);
        Assert.Equal(start, restored.CurrentAnchor);
        restored.SelectKey(PaneExpansionStateKey.Default);
        Assert.True(restored.IsUnspecified);
    }
}
