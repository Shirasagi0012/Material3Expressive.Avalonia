using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Material3Expressive.Catalog;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record TabIndicatorLayoutConfig(bool Native = false, bool Scrollable = false, bool Rtl = false,
    string Mode = "elastic", string Action = "none");

[ParitySuite("tab-indicator-layout")]
public sealed class TabIndicatorLayoutCases
{
    public static IEnumerable<CaseData<TabIndicatorLayoutConfig>> StaticConfigurations()
    {
        foreach (var native in new[] { false, true })
        foreach (var scrollable in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        foreach (var mode in new[] { "elastic", "oversize", "undersize", "tall" })
            yield return Data($"static.{mode}.{native}.{scrollable}.{rtl}".ToLowerInvariant(), new(native, scrollable, rtl, mode));
    }
    public static IEnumerable<CaseData<TabIndicatorLayoutConfig>> DynamicConfigurations()
    {
        foreach (var native in new[] { false, true })
        foreach (var scrollable in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        foreach (var action in new[] { "reverse", "content" })
            yield return Data($"dynamic.{action}.{native}.{scrollable}.{rtl}".ToLowerInvariant(), new(native, scrollable, rtl, Action: action));
    }
    private static CaseData<TabIndicatorLayoutConfig> Data(string id, TabIndicatorLayoutConfig config) => new(id, id, config);

    [ParityScenario("static", Data = nameof(StaticConfigurations))]
    public async Task Static(CaptureWriter writer)
    {
        await using var host = new AvaloniaHost(writer, 384, 180);
        var (scene, indicator) = Create(host, writer.Metadata.ReadConfig<TabIndicatorLayoutConfig>());
        host.Mount(scene.Root); host.Frame(-1000); host.Frame(0);
        writer.Submit(host.Snapshot("initial", "initial", Measure(host, indicator)));
    }
    [ParityScenario("changes", Data = nameof(DynamicConfigurations))]
    public async Task Changes(CaptureWriter writer)
    {
        await using var host = new AvaloniaHost(writer, 384, 180);
        var config = writer.Metadata.ReadConfig<TabIndicatorLayoutConfig>(); var (scene, indicator) = Create(host, config);
        host.Mount(scene.Root); host.Frame(-1000); host.Frame(0);
        void Sample(string id, bool image = true) => writer.Submit(host.Snapshot(id, id, Measure(host, indicator), image));
        void Times(params long[] times) { foreach (var time in times) { host.AdvanceWithFrames(time); host.Draw(); Sample($"time-{time}"); } }
        void Change(long time, string id, Action action) { host.AdvanceWithFrames(time); action(); writer.Record(time, "mutation", id); host.Draw(); host.Frame(time); Sample(id); }
        Sample("initial");
        if (config.Action == "reverse")
        {
            Change(1000, "last", () => scene.Select(4)); Times(16000, 32000, 64000);
            Change(65000, "first", () => scene.Select(0)); Times(80000, 96000, 160000, 400000, 1000000);
        }
        else
        {
            Change(1000, "select-second", () => scene.Select(1)); Times(16000, 64000);
            Change(65000, "grow-first", () => scene.Labels[0].PreferredWidth = 112); Times(80000, 128000, 400000);
            Change(401000, "shrink-first", () => scene.Labels[0].PreferredWidth = 24); Times(416000, 480000, 1000000);
        }
        host.AdvanceWithFrames(1100000); host.Draw(); Sample("passive-late", false);
    }
    private static (TabRowCases.TabScene Scene, TabIndicatorLayout Indicator) Create(AvaloniaHost host, TabIndicatorLayoutConfig config)
    {
        var scene = new TabRowCases.TabScene(host, new TabRowConfig(Scrollable: config.Scrollable, Native: config.Native, Rtl: config.Rtl, Count: 5));
        TabIndicatorLayout indicator = config.Mode == "elastic"
            ? new ElasticTabIndicator() : new FixedIndicator(config.Mode);
        indicator.Child = new Border { Background = new SolidColorBrush(Color.Parse("#8055AADD")) };
        TabRowAppearance.SetIndicator(scene.Row, new FuncControlTemplate((_, _) => indicator));
        return (scene, indicator);
    }
    private static ProbePoint[] Measure(AvaloniaHost host, TabIndicatorLayout indicator) =>
    [
        new("indicator", "indicator", null, AvaloniaMeasurements.Geometry(indicator.Child!, host.Window).Where(x => x.Name is "box" or "size").ToArray()),
        new("layout", "state", null,
        [
            Measurement.Numeric("selected", indicator.SelectedIndex, "index", definition: "tab-custom.selected-index"),
            Measurement.Numeric("minWidth", indicator.MinimumSize.Width, "dip", definition: "tab-custom.min-width"),
            Measurement.Numeric("maxWidth", indicator.MaximumSize.Width, "dip", definition: "tab-custom.max-width"),
            Measurement.Numeric("maxHeight", indicator.MaximumSize.Height, "dip", definition: "tab-custom.max-height"),
            Measurement.Numeric("selectedStart", indicator.TabPositions[indicator.SelectedIndex].Left, "dip", definition: "tab-custom.selected-start"),
            Measurement.Numeric("selectedEnd", indicator.TabPositions[indicator.SelectedIndex].Right, "dip", definition: "tab-custom.selected-end")
        ])
    ];

    private sealed class FixedIndicator(string mode) : TabIndicatorLayout
    {
        protected override Size MeasureIndicator(Size availableSize)
        {
            var width = mode == "undersize" ? 20 : 315;
            var height = mode == "undersize" ? 12 : mode == "tall" ? 72 : 48;
            var size = new Size(width, height);
            Child!.Measure(size);
            return size;
        }
        protected override Size ArrangeIndicator(Size finalSize)
        {
            Child!.Arrange(new Rect(finalSize));
            return finalSize;
        }
    }
}
