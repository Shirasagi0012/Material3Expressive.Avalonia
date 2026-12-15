using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record TimeScrollConfig(bool Clock24 = true, bool Toggle = false, bool Dark = false,
    bool Rtl = false, string Action = "none");

[ParitySuite("time-scroll")]
public sealed class TimeScrollCases
{
    public static IEnumerable<CaseData<TimeScrollConfig>> Configurations()
    {
        foreach (var clock24 in new[] { false, true })
        foreach (var toggle in new[] { false, true })
        foreach (var dark in new[] { false, true })
            yield return new($"static.{(clock24 ? "24h" : "12h")}.{(toggle ? "toggle" : "contained")}.{(dark ? "dark" : "light")}",
                "scroll field typography, page height and palette", new(clock24, toggle, dark));
        yield return new("static.rtl", "RTL time scroll placement", new(Rtl: true));
        foreach (var action in new[] { "selection", "reverse", "theme", "detach", "detach-commit" })
            yield return new($"dynamic.{action}", "per-page animation and lifecycle", new(Action: action));
        yield return new("dynamic.reverse-both", "reverse both wheels in the afternoon",
            new(Clock24: false, Action: "reverse-both"));
        yield return new("dynamic.detach-shared", "shared time changes while both wheels are detached",
            new(Action: "detach-shared"));
    }

    [ParityScenario("presentation", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<TimeScrollConfig>();
        await using var host = new AvaloniaHost(writer, 420, 240);
        void Theme(bool dark)
        {
            CaseDefaults.SetThemeColors(host, dark);
            CaseDefaults.SetColorRoles(host, dark, Sys.Color.Outline, Sys.Color.SurfaceContainerLowest);
        }
        Theme(c.Dark);
        var picker = new TimeScroll { SelectedTime = new(8, 30), Is24Hour = c.Clock24,
            Margin = new Thickness(16), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        if (c.Action is "detach-shared" or "reverse-both")
            picker.State = new TimePickerState(c.Action == "reverse-both" ? 20 : 8, 30, c.Clock24);
        if (c.Toggle) picker.Toggle = new Border { Width = 24, Height = 24, Background = Brushes.Magenta };
        var root = new Grid { Children = { picker } };
        host.Mount(root); host.Frame(0);
        void Sample(string id)
        {
            var attached = picker.IsAttachedToVisualTree();
            var points = new List<ProbePoint> { new("picker", "time-scroll", null, [
                Measurement.Flag("attached", attached, definition: "time-scroll.attached"),
                Measurement.Numeric("hour", picker.State?.Hour ?? picker.SelectedTime.Hour, "hour", definition: "time-picker.selected-hour"),
                Measurement.Numeric("minute", picker.State?.Minute ?? picker.SelectedTime.Minute, "minute", definition: "time-picker.selected-minute")]) };
            if (attached)
            {
                points.Add(new("layout", "time-scroll-layout", "picker", AvaloniaMeasurements.Geometry(picker, host.Window, physicalCorners: true)));
                var fields = picker.GetVisualDescendants().OfType<ScrollField>().ToArray();
                var hours = fields.Single(p => p.Name == "PART_HourScroll");
                var minutes = fields.Single(p => p.Name == "PART_MinuteScroll");
                if (c.Action is "detach-shared" or "reverse-both")
                {
                    foreach (var (name, field) in new[] { ("hour", hours), ("minute", minutes) })
                        points.Add(new(name, "scroll-field", "picker", [
                            Measurement.Numeric("targetPage", field.State!.TargetPage, "index", definition: "scroll-field.target-page")]));
                }
                Numbers(hours, "hour", 8, 9);
                if (c.Action == "reverse-both") Numbers(minutes, "minute", 30, 31);
            }
            writer.Submit(host.Snapshot(id, id, points.ToArray()));

            void Numbers(ScrollField field, string name, int first, int second)
            {
                foreach (var item in field.GetVisualDescendants().OfType<ScrollFieldNumber>())
                {
                    if (item.Index != first && item.Index != second) continue;
                    var color = ((ISolidColorBrush)item.Foreground!).Color;
                    points.Add(new($"{name}-{item.Index}", "scroll-item", "picker", [
                        Measurement.Numeric("fontSize", item.FontSize, "sp", category: "text", definition: "time-scroll.item.font-size"),
                        Measurement.Numeric("fontWeight", (int)item.FontWeight, "weight", category: "text", definition: "time-scroll.item.font-weight"),
                        Measurement.Vector("color", "color", [color.R, color.G, color.B, color.A], "rgba8", "none", "properties", definition: "time-scroll.item.color")
                    ]));
                }
            }
        }
        void Change(long time, string id, Action action) { host.AdvanceWithFrames(time); action(); writer.Record(time, "mutation", id); host.Draw(); Sample(id); }
        void At(params long[] times) { foreach (var time in times) { host.AdvanceWithFrames(time); host.Draw(); Sample($"time-{time}"); } }
        Sample("initial");
        if (c.Action == "none") return;
        if (c.Action == "reverse-both")
        {
            Change(1000, "both-forward", () => { picker.State!.Hour = 21; picker.State.Minute = 31; });
            At(16000, 32000, 48000, 64000);
            Change(65000, "both-reverse", () => { picker.State!.Hour = 20; picker.State.Minute = 30; });
            At(80000, 96000, 112000, 128000, 160000, 320000, 640000);
            return;
        }
        if (c.Action == "detach-shared")
        {
            Change(1000, "detach", () => root.Children.Clear());
            At(16000);
            Change(17000, "set-detached-time", () => { picker.State!.Hour = 14; picker.State.Minute = 45; });
            At(32000);
            Change(33000, "reattach", () => root.Children.Add(picker));
            At(48000, 64000, 128000, 320000);
            return;
        }
        Change(1000, "select-nine", () => picker.SelectedTime = new(9, 30));
        At(16000, 32000, 48000, 64000);
        if (c.Action == "reverse") Change(65000, "reverse-eight", () => picker.SelectedTime = new(8, 30));
        if (c.Action == "theme") Change(65000, "dark-theme", () => Theme(true));
        if (c.Action == "detach-commit")
        {
            // The Compose wrapper reads conditional content in composition.
            // Keep the immediate removal trace and also compare committed trees.
            void SetAttached(bool attached)
            {
                if (attached) root.Children.Add(picker);
                else root.Children.Clear();
            }
            Change(65000, "request-detach", () => host.Window.AnimationRoot.ScheduleFrameCommit(() => SetAttached(false)));
            At(80000);
            Change(81000, "request-reattach", () => host.Window.AnimationRoot.ScheduleFrameCommit(() => SetAttached(true)));
        }
        if (c.Action == "detach")
        {
            Change(65000, "detach", () => root.Children.Clear());
            At(80000);
            Change(81000, "reattach", () => root.Children.Add(picker));
        }
        if (c.Action is "reverse" or "selection") At(80000);
        At(96000, 112000, 128000, 160000, 320000, 640000);
    }
}
