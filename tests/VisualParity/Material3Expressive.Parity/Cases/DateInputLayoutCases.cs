using System.Globalization;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using DatePicker = Material3Expressive.Components.DatePicker;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record DateInputLayoutConfig(bool Range, bool Rtl = false, bool Header = false);

[ParitySuite("date-input-layout")]
public sealed class DateInputLayoutCases
{
    public static IEnumerable<CaseData<DateInputLayoutConfig>> Configurations()
    {
        yield return new("dynamic.single", "Single date and error padding", new(false));
        yield return new("dynamic.range", "Equal columns with a wrapping error", new(true));
        yield return new("dynamic.rtl", "Physical column positions in RTL", new(true, true));
        yield return new("dynamic.header", "Range headline and fields in the same font", new(true, Header: true));
    }

    [ParityScenario("layout", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<DateInputLayoutConfig>();
        await using var host = new AvaloniaHost(writer, 432, 340);
        CaseDefaults.SetThemeColors(host, false);
        CaseDefaults.SetColorRoles(host, false, Sys.Color.SurfaceContainerHigh, Sys.Color.Outline, Sys.Color.Error);
        Control picker = c.Range ? new DateRangePicker() : new DatePicker();
        picker.SetValue(DatePicker.CultureProperty, CultureInfo.GetCultureInfo("en-US"));
        picker.SetValue(DatePicker.AutoFocusInputProperty, false);
        picker.SetValue(DatePicker.DisplayModeProperty, DatePickerDisplayMode.Input);
        picker.SetValue(DatePicker.DisplayedMonthProperty, new DateOnly(2024, 2, 1));
        picker.SetValue(DatePicker.ShowTitleProperty, c.Header);
        picker.SetValue(DatePicker.ShowHeadlineProperty, c.Header);
        picker.SetValue(DatePicker.ShowModeToggleProperty, c.Header);
        picker.FlowDirection = c.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        picker.Margin = new(16);
        picker.Width = 400;
        picker.HorizontalAlignment = HorizontalAlignment.Left;
        picker.VerticalAlignment = VerticalAlignment.Top;
        host.Mount(new Grid { Background = Brushes.White, Children = { picker } });
        host.Frame(0);
        var fields = picker.GetVisualDescendants().OfType<TextBox>().ToArray();
        string[] samples = ["empty", "filled", "narrow", "invalid", "leap", "odd"];
        for (var frame = 1; frame <= samples.Length * 20; frame++)
        {
            var time = frame * 16000L;
            host.AdvanceTo(time);
            switch (frame)
            {
                case 21: SetText("02102024"); break;
                case 41: picker.Width = 320; break;
                case 61: SetText("02292023"); break;
                case 81: SetText("02292024"); break;
                case 101: picker.Width = 359.75; break;
            }
            host.Frame(time);
            if (frame % 20 != 0) continue;
            var id = samples[frame / 20 - 1];
            var points = new List<ProbePoint> { new("picker", "date-picker", null, Box(picker)) };
            for (var i = 0; i < fields.Length; i++)
            {
                var field = fields[i];
                // LayoutNode.coordinates on the editable semantics node covers
                // the outline and supporting slot, below the cutout label inset.
                var decoration = field.FindDescendantOfType<TextFieldLayout>()!;
                var top = decoration.ContainerBounds.Top;
                var inner = new Rect(0, top, decoration.Bounds.Width, decoration.Bounds.Height - top);
                var box = AvaloniaMeasurements.Geometry(decoration, host.Window, inner, "TextFieldLayout below cutout");
                points.Add(new($"input{i}", "date-input", null, [.. box.Where(m => m.Name is "box" or "size"),
                    Measurement.Text("label", ControlAutomationPeer.CreatePeerForElement(field)!.GetName() ?? ""),
                    Measurement.Text("digits", string.Concat((field.Text ?? "").Where(char.IsDigit))),
                    Measurement.Flag("error", MaterialTextField.GetIsError(field))]));
            }
            writer.Submit(host.Snapshot(id, id, points.ToArray()));
        }

        Measurement[] Box(Control control) => AvaloniaMeasurements.Geometry(control, host.Window)
            .Where(m => m.Name is "box" or "size").ToArray();
        void SetText(string digits)
        {
            fields[0].Text = digits;
            Dispatcher.UIThread.RunJobs();
        }
    }
}
