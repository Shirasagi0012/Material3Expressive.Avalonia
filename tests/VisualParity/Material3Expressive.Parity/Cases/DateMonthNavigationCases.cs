using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using DatePicker = Material3Expressive.Components.DatePicker;

namespace Material3Expressive.Parity;

public sealed record DateMonthNavigationConfig(bool Rtl, int Width = 360, bool Roboto = false);

[ParitySuite("date-month-navigation")]
public sealed class DateMonthNavigationCases
{
    public static IEnumerable<CaseData<DateMonthNavigationConfig>> Configurations()
    {
        yield return new("ltr", "Month navigation and tooltip", new(false));
        yield return new("rtl", "Mirrored month navigation and tooltip", new(true));
        yield return new("wide.ltr", "Wide US calendar in Roboto", new(false, 400, true));
        yield return new("wide.rtl", "Mirrored wide US calendar in Roboto", new(true, 400, true));
        yield return new("narrow.ltr", "Constrained US calendar in Roboto", new(false, 320, true));
    }

    [ParityScenario("menu", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<DateMonthNavigationConfig>();
        var rtl = config.Rtl;
        await using var host = new AvaloniaHost(writer, config.Width + 40, 560, new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess));
        host.Window.Template = new FuncControlTemplate<Window>((owner, names) => {
            var presenter = new ContentPresenter();
            presenter.Bind(ContentPresenter.ContentProperty, owner.GetObservable(ContentControl.ContentProperty));
            var layers = new VisualLayerManager { Name = "PART_VisualLayerManager", Child = presenter };
            names.Register(layers.Name, layers); return layers;
        });
        CaseDefaults.SetThemeColors(host, false);
        var picker = new DatePicker { Width = config.Width, Margin = new Thickness(16), MinYear = 2020, MaxYear = 2029,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Culture = CultureInfo.GetCultureInfo("en-US"), DisplayedMonth = new(2024, 2, 1) };
        host.Mount(new Grid { Background = Brushes.White, Children = { picker } }); host.Frame(0);
        Button Menu() => picker.GetVisualDescendants().OfType<Button>().Single(b => b.Content is string && b.GetVisualDescendants().OfType<MaterialIcon>().Any(i => i.ContentDescription != null));
        Point Center(Control button) => button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), host.Window)!.Value;
        for (long t = 16000; t <= 2240000; t += 16000)
        {
            host.AdvanceTo(t);
            if (t == 528000) host.Input("move", Center(picker.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Change to next month")));
            if (t == 896000) host.Input("move", new Point(config.Width + 38, 555));
            if (t is 1088000 or 1104000 or 1760000 or 1776000) host.Input(t is 1088000 or 1760000 ? "down" : "up", Center(Menu()));
            host.Frame(t);
            if (t is 512000 or 592000 or 848000 or 1056000 or 1664000 or 2240000)
            {
                var menu = Menu();
                var geometry = new List<Measurement>();
                if (t == 512000)
                {
                    var label = menu.GetVisualDescendants().OfType<TextBlock>().Single(b => b.Text == "February 2024");
                    var caret = menu.GetVisualDescendants().OfType<MaterialIcon>().Single();
                    var weekdays = picker.GetVisualDescendants().OfType<TextBlock>().Where(b => b.Classes.Contains("date-weekday")).ToArray();
                    Button Day(int day) => picker.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, new DateOnly(2024, 2, day)));
                    void Metric(string key, double value) =>
                        geometry.Add(Measurement.Numeric(key, value, "dip", definition: $"date.month-menu.{key}"));
                    Metric("month-width", label.Bounds.Width);
                    Metric("month-height", label.Bounds.Height);
                    Metric("month-x", Center(label).X);
                    Metric("month-y", Center(label).Y);
                    Metric("arrow-x", Center(caret).X);
                    var next = picker.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Change to next month");
                    Metric("next-y", Center(next).Y);
                    Metric("sunday-x", Center(weekdays[0]).X);
                    Metric("saturday-x", Center(weekdays[^1]).X);
                    Metric("day-4-x", Center(Day(4)).X);
                    Metric("day-10-x", Center(Day(10)).X);
                }
                var points = new[] { new ProbePoint("navigation", "month-menu", null, [
                    Measurement.Text("action", AutomationProperties.GetName(menu)!, definition: "date.month-menu.action"),
                    Measurement.Numeric("arrows", picker.GetVisualDescendants().OfType<TooltipBox>().Where(box => box.Name != "PART_ModeTooltip").Count(), "count", definition: "date.month-menu.arrows"),
                    .. geometry]) };
                writer.Submit(host.Snapshot($"frame-{t}", $"frame-{t}", points));
            }
        }
    }
}
