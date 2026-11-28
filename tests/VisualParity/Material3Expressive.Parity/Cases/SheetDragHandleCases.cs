using System.Globalization;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Parity;

public sealed record SheetDragHandleConfig(string Constraint = "natural", bool Rtl = false, string Culture = "en-US");

[ParitySuite("sheet-drag-handle")]
public class SheetDragHandleCases
{
    public static IEnumerable<CaseData<SheetDragHandleConfig>> Configurations()
    {
        yield return new("dynamic.natural", "Natural dimensions, two shapes and restoration", new());
        yield return new("dynamic.rtl", "Logical cut corners and localized accessible description", new(Rtl: true, Culture: "zh-TW"));
        yield return new("dynamic.large", "Minimum constraints expand the surface inside the padding", new("large"));
        yield return new("dynamic.small", "Constraints below the padding leave no painted height", new("small"));
    }

    [ParityScenario("grip", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<SheetDragHandleConfig>();
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(config.Culture);
        try
        {
            await using var host = new AvaloniaHost(writer, 120, 100);
            CaseDefaults.SetThemeColors(host, false);
            var handle = new BottomSheetDragHandle { FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            if (config.Constraint != "natural")
            {
                handle.Width = config.Constraint == "large" ? 80 : 18;
                handle.Height = config.Constraint == "large" ? 64 : 30;
            }
            Canvas.SetLeft(handle, 16);
            Canvas.SetTop(handle, 12);
            host.Mount(new Canvas { Background = Brushes.White, Children = { handle } });
            host.Frame(0);
            var peer = ControlAutomationPeer.CreatePeerForElement(handle)!;
            void Sample(string id) => writer.Submit(host.Snapshot(id, id, [
                new("handle", "grip", null, AvaloniaMeasurements.Geometry(handle, host.Window)
                    .Where(m => m.Name is "box" or "size")
                    .Append(Measurement.Text("description", peer.GetName()!, definition: "sheet.handle.description")).ToArray())]));
            Sample("default");
            handle.HandleWidth = 52.25;
            handle.HandleHeight = 12.5;
            handle.Background = new SolidColorBrush(Color.Parse("#993E468A"));
            handle.Shape = new CutCornerShape { TopStart = new(8, RelativeUnit.Absolute), BottomEnd = new(4, RelativeUnit.Absolute) };
            host.Frame(16000);
            Sample("custom");
            handle.ClearValue(BottomSheetDragHandle.HandleWidthProperty);
            handle.ClearValue(BottomSheetDragHandle.HandleHeightProperty);
            handle.ClearValue(BottomSheetDragHandle.BackgroundProperty);
            handle.Shape = null;
            host.Frame(32000);
            Sample("restored");
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }
}
