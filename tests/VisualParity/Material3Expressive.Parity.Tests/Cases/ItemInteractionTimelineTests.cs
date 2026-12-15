using Avalonia.Headless.XUnit;
using Material3Expressive.Parity;
using Xunit;
using static Material3Expressive.Parity.Tests.ParityFixture;

namespace Material3Expressive.Parity.Tests;

public sealed class ItemInteractionTimelineTests
{
    [Fact]
    public void ItemSourceActionsKeepNativeActivationLimitedToSupportedControls()
    {
        string[] expected = ["press", "overlap", "replace", "disable", "hover-drag", "reattach"];
        string[] withActivation = [.. expected, "null-native"];
        var menus = MenuInteractionSourceCases.Configurations().Select(c => c.Config).GroupBy(c => c.Kind);
        Assert.Equal(["baseline", "expressive", "checkable", "selectable", "native-baseline", "native-expressive"],
            menus.Select(g => g.Key));
        foreach (var menu in menus)
            Assert.Equal(menu.Key.StartsWith("native-") ? expected : withActivation, menu.Select(c => c.Action));

        var options = ComboBoxSourceCases.Options().Select(c => c.Config).GroupBy(c => c.Kind);
        Assert.Equal(["combo-baseline", "combo-expressive"], options.Select(g => g.Key));
        Assert.All(options, group => Assert.Equal(expected, group.Select(c => c.Action)));

        var selection = SelectionInteractionSourceCases.Configurations().Select(c => c.Config).GroupBy(c => c.Kind);
        Assert.Equal(["checkbox", "tri", "radio"], selection.Select(g => g.Key));
        Assert.All(selection, group => Assert.Equal(withActivation, group.Select(c => c.Action)));
    }

    [AvaloniaTheory]
    [InlineData("menu-source")]
    [InlineData("selection-source")]
    public async Task ReattachingItemKeepsOffTreeFramesOutOfSamples(string suite)
    {
        var (capture, _) = suite == "menu-source"
            ? await Actual(new MenuInteractionSourceCases().Behavior, metadata: CaseMetadata.Create(
                "menu-source.fixture", "Menu", suite, "behavior", new MenuSourceConfig("checkable", "reattach")))
            : await Actual(new SelectionInteractionSourceCases().Behavior, metadata: CaseMetadata.Create(
                "selection-source.fixture", "Selection", suite, "behavior", new SelectionSourceConfig("tri", "reattach")));
        Assert.Empty(capture.Errors);
        (long, string)[] mutations =
        [
            (1000, "press"), (65000, "detach"), (66000, "unmounted-press"), (81000, "reattach"),
            (161000, "old-release"), (177000, "new-press"), (241000, "release")
        ];
        Assert.Equal(mutations, capture.Trace.Where(t => t.Operation == "mutation").Select(t => (t.TimeUs, t.Detail)));
        foreach (var (time, _) in mutations)
            Assert.Contains(capture.Trace, t => t.Operation == "frame" && t.TimeUs == time);
        Assert.Equal(["initial", "press", "time-16000", "time-64000", "reattach", "time-96000", "time-160000",
            "old-release", "new-press", "time-192000", "time-240000", "release", "time-256000", "time-320000",
            "time-400000", "time-800000"], capture.Samples.Select(s => s.Id));
        Assert.All(capture.Samples, sample =>
        {
            Assert.Equal(sample.TimeUs, sample.FrameTimeUs);
            var state = Assert.Single(sample.Points).Measurements.Single(m => m.Name == "state");
            Assert.Equal(suite == "menu-source" ? 1 : 2, state.Numbers!.Single());
        });
    }
}
