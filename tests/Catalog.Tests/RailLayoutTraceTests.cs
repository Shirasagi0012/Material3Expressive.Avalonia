using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Headless.XUnit;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Xunit;

namespace Catalog.Tests;

public sealed class RailLayoutTraceTests
{
    private sealed class CustomModal : ModalWideNavigationRail;
    private sealed class CustomItem : WideNavigationRailItem;

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Settled_detection_reads_the_component_that_owns_the_motion(bool modal)
    {
        WideNavigationRail rail = modal ? new CustomModal() : new WideNavigationRail();
        rail.Items.Add(new CustomItem { Label = "Inbox" });
        var window = new Window { Content = rail, Width = 480, Height = 440 };
        try
        {
            window.Show();
            window.UpdateLayout();
            using var trace = new RailLayoutTrace(window, rail);
            Assert.False(trace.HasPendingMotion());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Shared_and_replaced_states_write_independent_traces_with_layout_data()
    {
        var shared = new PageRailState();
        var first = new WideNavigationRail
        {
            State = shared, Name = "First", Items = { new WideNavigationRailItem { Label = "One" } },
        };
        var second = new WideNavigationRail
        {
            State = shared, Name = "Second", Items = { new WideNavigationRailItem { Label = "Two" } },
        };
        var window = new Window
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { first, second } },
            Width = 920, Height = 440,
        };
        var directory = Directory.CreateTempSubdirectory("m3-rail-");
        try
        {
            window.Show();
            using (new RailLayoutTrace(window, first, directory.FullName))
            using (new RailLayoutTrace(window, second, directory.FullName))
            {
                await shared.ExpandAsync();
                window.UpdateLayout();
                first.State = new PageRailState();
                await first.State.ExpandAsync();
                await shared.CollapseAsync();
                window.UpdateLayout();
            }
            await shared.ExpandAsync();
            await first.State.CollapseAsync();

            var results = directory.GetFiles("*.jsonl").Select(file =>
            {
                var lines = File.ReadAllLines(file.FullName);
                using var start = JsonDocument.Parse(lines[0]);
                using var sample = JsonDocument.Parse(lines[1]);
                using var end = JsonDocument.Parse(lines[^1]);
                var item = sample.RootElement.GetProperty("items")[0];
                var name = start.RootElement.GetProperty("rail").GetString();
                Assert.Equal(name == "First" ? "One" : "Two", item.GetProperty("label").GetString());
                Assert.True(item.GetProperty("railMotion").GetProperty("minimumHeightPx").GetDouble() > 0);
                var calculated = item.GetProperty("calculated");
                Assert.Equal(4, calculated.GetProperty("indicatorBoxPx").GetArrayLength());
                Assert.Equal(JsonValueKind.Number, calculated.GetProperty("centerOffsetYBeforeEndpointCorrectionPx").ValueKind);
                Assert.Equal(lines.Length - 2, end.RootElement.GetProperty("samples").GetInt32());
                return (name, end.RootElement.GetProperty("reason").GetString());
            }).ToList();
            Assert.Equal(4, results.Count);
            Assert.Contains(("First", "state-replaced"), results);
            Assert.Contains(("First", "window-closed"), results);
            Assert.Contains(("Second", "interrupted-by-new-target"), results);
            Assert.Contains(("Second", "window-closed"), results);
        }
        finally
        {
            window.Close();
            foreach (var file in directory.GetFiles("*.jsonl")) file.Delete();
            directory.Delete();
        }
    }

    [AvaloniaFact]
    public async Task Tracing_detaches_the_original_state_after_a_rail_rebind()
    {
        var original = new PageRailState();
        var rail = new WideNavigationRail { State = original };
        var window = new Window { Content = rail, Width = 400, Height = 440 };
        try
        {
            window.Show();
            using (new RailLayoutTrace(window, rail))
            {
                rail.State = new PageRailState();
                await original.ToggleAsync();
            }
            await original.ToggleAsync();
        }
        finally { window.Close(); }
    }
}
