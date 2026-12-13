using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Material3Expressive.Foundation;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record DockedResultsConfig(bool Reverse);

[ParitySuite("docked-search-results")]
public sealed class DockedSearchResultsCases
{
    public static IEnumerable<CaseData<DockedResultsConfig>> Configurations() =>
        [new("filter", "Filter the Catalog suggestions while opening", new(false)),
         new("reverse", "Filter while closing and reopen with the latest query", new(true))];

    [ParityScenario("catalog", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        await using var host = new AvaloniaHost(writer, 420, 600);
        CaseDefaults.SetThemeColors(host, false);
        host.Window.Resources[Sys.Color.SurfaceContainerHigh] = Color.Parse("#ECE6F0");
        host.Window.Resources[Sys.Color.Outline] = Color.Parse("#79747E");
        var demo = new SearchBarDemo();
        var bar = demo.FindControl<DockedSearchBar>("Search")!;
        var field = (SearchBarInputField)bar.InputField!;
        // Keep the production query handler, scroll viewer, result rows and selection handler.
        ((Panel)bar.Parent!).Children.Remove(bar);
        host.Mount(new Grid { Margin = new Thickness(16), Children = { bar } });
        var edit = (IValueProvider)ControlAutomationPeer.CreatePeerForElement(field)!;
        edit.SetValue("Card");
        host.Draw();
        host.Frame(0);
        void Sample(string id)
        {
            var rows = bar.GetVisualDescendants().OfType<ClickableSurface>().Count(x => x.Content is ListItem);
            var points = new List<ProbePoint>
            {
                new("bar", "docked-search-bar", null, AvaloniaMeasurements.Geometry(bar, host.Window).ToArray()),
                new("input", "input-slot", "bar", AvaloniaMeasurements.Geometry(field, host.Window).ToArray()),
                new("results", "search-results", "bar", [
                    Measurement.Numeric("rows", rows, "count", definition: "search-results.presented-suggestions"),
                    Measurement.Text("query", field.Text ?? "", "text", "search-results.query")])
            };
            if (bar.GetVisualDescendants().OfType<FrameCommittedContentPresenter>().SingleOrDefault()?.Child is ScrollViewer viewport)
                points.Add(new("viewport", "results-slot", "bar", AvaloniaMeasurements.Geometry(viewport, host.Window).ToArray()));
            writer.Submit(host.Snapshot(id, id, points.ToArray()));
        }
        void At(long time, Action? action = null, string? id = null)
        {
            host.AdvanceWithFrames(time);
            action?.Invoke();
            host.Draw();
            Sample(id ?? $"time-{time}");
        }
        Sample("initial");
        At(1000, () => bar.IsExpanded = true, "open");
        At(208000);
        At(209000, () => edit.SetValue(""), "all");
        At(224000); At(240000);
        At(241000, () => edit.SetValue("xyz"), "empty");
        At(256000); At(272000);
        At(273000, () => edit.SetValue("Card"), "one");
        At(274000, () => edit.SetValue(""), "latest");
        var reverse = writer.Metadata.ReadConfig<DockedResultsConfig>().Reverse;
        if (reverse) At(275000, () => bar.IsExpanded = false, "close");
        At(288000); At(320000); At(416000);
        At(417000, () => edit.SetValue("Card"), "short");
        if (reverse) At(418000, () => bar.IsExpanded = true, "reopen");
        At(432000); At(480000); At(640000); At(1120000);
        demo.Close();
    }
}
