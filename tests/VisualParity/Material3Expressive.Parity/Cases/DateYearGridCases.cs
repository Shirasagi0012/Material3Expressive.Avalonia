using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Automation;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Parity;

public sealed record DateYearGridConfig(int InitialYear = 2024, bool Rtl = false, bool Wheel = false);

[ParitySuite("date-year-grid")]
public sealed class DateYearGridCases
{
    public static IEnumerable<CaseData<DateYearGridConfig>> Configurations()
    {
        yield return new("start", "First row at start of year range", new(1900));
        yield return new("end", "Backfill final partial row", new(2099));
        yield return new("wheel.ltr", "Wheel over a middle year", new(Wheel: true));
        yield return new("wheel.rtl", "Wheel over a middle year in RTL", new(Rtl: true, Wheel: true));
    }

    [ParityScenario("years", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<DateYearGridConfig>();
        await using var host = new AvaloniaHost(writer, 400, 560);
        CaseDefaults.SetThemeColors(host, false);
        var picker = new DatePicker
        {
            Width = 360, MinYear = 1900, MaxYear = 2099, Culture = CultureInfo.GetCultureInfo("en-US"),
            DisplayedMonth = new(c.InitialYear, 2, 1), Margin = new Thickness(16),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
        host.Mount(new Grid { Children = { picker } }); host.Frame(0);
        for (long time = 16000; time <= 512000; time += 16000) host.Frame(time);
        var toggle = picker.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Activate to change the year");
        var center = toggle.TranslatePoint(new Point(toggle.Bounds.Width / 2, toggle.Bounds.Height / 2), host.Window)!.Value;
        host.AdvanceTo(512000); host.Input("down", center); host.Frame(512000);
        host.AdvanceTo(528000); host.Input("up", center); host.Frame(528000);
        for (long time = 544000; time <= 1168000; time += 16000) host.Frame(time);
        var grid = picker.GetVisualDescendants().OfType<DatePickerLazyColumn>().Single();
        void Sample(string id)
        {
            var origin = grid.TranslatePoint(default, host.Window)!.Value;
            var end = grid.TranslatePoint(new Point(grid.Bounds.Width, 0), host.Window)!.Value;
            var left = Math.Min(origin.X, end.X);
            var points = new List<ProbePoint>();
            foreach (var button in grid.GetVisualDescendants().OfType<Button>())
            {
                var corner = button.TranslatePoint(default, host.Window)!.Value;
                var other = button.TranslatePoint(new Point(button.Bounds.Width, 0), host.Window)!.Value;
                var y = corner.Y - origin.Y;
                if (y >= grid.Bounds.Height || y + button.Bounds.Height <= 0) continue;
                points.Add(new ProbePoint($"year-{button.Tag}", "year", null, [
                    Measurement.Numeric("x", Math.Min(corner.X, other.X) - left, "dip", definition: "year.x"),
                    Measurement.Numeric("y", y, "dip", definition: "year.y"),
                    Measurement.Flag("selected", button.Classes.Contains("selected"), definition: "year.selected")]));
            }
            if (points.Count == 0) throw new InvalidOperationException("No years in the viewport.");
            points.Add(new ProbePoint("viewport", "year-viewport", null, [
                Measurement.Numeric("top", origin.Y, "dip", definition: "year-viewport.top"),
                Measurement.Numeric("height", grid.Bounds.Height, "dip", definition: "year-viewport.height")]));
            writer.Submit(host.Snapshot(id, id, points.OrderBy(p => p.Id).ToArray()));
        }
        Sample("opened");
        if (!c.Wheel) return;
        for (long time = 1184000; time <= 1664000; time += 16000)
        {
            host.AdvanceTo(time);
            if (time == 1184000)
            {
                host.Window.MouseWheel(new Point(192, 300), new Vector(0, -3), RawInputModifiers.None);
                writer.Record(time, "input", "vertical wheel over years");
            }
            host.Frame(time);
            if (time is 1184000 or 1216000 or 1280000 or 1408000 or 1664000) Sample($"wheel-{time}");
        }
    }
}
