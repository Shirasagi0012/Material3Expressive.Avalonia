using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Parity;

public sealed record OverlayInsetsConfig(bool Rtl);

[ParitySuite("overlay-insets")]
public sealed class OverlayInsetsCases
{
    public static IEnumerable<CaseData<OverlayInsetsConfig>> Dialogs()
    {
        foreach (var rtl in new[] { false, true })
            yield return new($"dialog.{(rtl ? "rtl" : "ltr")}", "Dialog safe area and keyboard at physical pixel boundaries", new(rtl));
    }

    [ParityScenario("dialog", Data = nameof(Dialogs))]
    public async Task DialogLayout(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<OverlayInsetsConfig>();
        await using var host = new AvaloniaHost(writer, 360, 260);
        host.UsePopupLayer(registerPresenter: false, bindBackground: true);
        host.Window.FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        MaterialWindowInsets.SetSystemBarsOverride(host.Window, new Thickness(15.25, 19.75, 31.25, 12.25));
        var content = new Border { Background = Brushes.Blue };
        var dialog = new Dialog
        {
            Width = 119.75, Height = 60.25, Content = content, IsOpen = true, AnimateTransition = false
        };
        host.Mount(new Grid { Background = Brushes.White, Children = { dialog } });
        host.Frame(-1000);
        host.Frame(0);

        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new ProbePoint("content", "content", null,
            AvaloniaMeasurements.Geometry(content, host.Window).Where(m => m.Name is "size" or "box").ToArray())]));

        void Change(long time, string id, Action change)
        {
            host.AdvanceWithFrames(time);
            change();
            writer.Record(time, "mutation", id);
            host.Draw();
            host.AdvanceWithFrames(time + 31000);
            Sample(id);
        }

        Sample("bars");
        Change(1000, "keyboard", () => MaterialWindowInsets.SetSoftwareKeyboardOverride(host.Window, new Thickness(0, 0, 0, 73.25)));
        Change(33000, "keyboard-only", () => dialog.UsePlatformInsets = false);
        Change(65000, "edge-to-edge", () => dialog.UseSoftwareKeyboardInset = false);
        Change(97000, "restored-bars", () => dialog.UsePlatformInsets = true);
    }

    public static IEnumerable<CaseData<OverlayInsetsConfig>> Menus()
    {
        foreach (var rtl in new[] { false, true })
            yield return new($"menu.{(rtl ? "rtl" : "ltr")}", "Menu placement within physical system bars", new(rtl));
    }

    [ParityScenario("menu", Data = nameof(Menus))]
    public async Task MenuLayout(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<OverlayInsetsConfig>();
        await using var host = new AvaloniaHost(writer, 360, 260);
        host.UsePopupLayer();
        MaterialWindowInsets.SetSystemBarsOverride(host.Window, new Thickness(15.25, 19.75, 31.25, 12.25));
        var anchor = new Border { Width = 24, Height = 24 };
        Canvas.SetLeft(anchor, config.Rtl ? 324 : 12);
        Canvas.SetTop(anchor, 80);
        var content = new Border { Width = 112, Height = 52, Background = Brushes.Blue };
        var menu = new DropdownMenuPopup
        {
            PlacementTarget = anchor, FlowDirection = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            IsOpen = true, Items = { content }
        };
        host.Mount(new Canvas { Background = Brushes.White, Children = { anchor, menu } });
        host.Frame(-1000);
        host.Frame(0);

        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new ProbePoint("content", "content", null,
            AvaloniaMeasurements.Geometry(content, host.Window).Where(m => m.Name is "size" or "box").ToArray())]));

        void Change(long time, string id, Action change)
        {
            host.AdvanceWithFrames(time);
            change();
            writer.Record(time, "mutation", id);
            host.Draw();
            host.AdvanceWithFrames(time + 31000);
            Sample(id);
        }

        host.AdvanceWithFrames(800000);
        Sample("bars");
        Change(801000, "keyboard", () => MaterialWindowInsets.SetSoftwareKeyboardOverride(host.Window, new Thickness(0, 0, 0, 120)));
        Change(833000, "changed-bars", () => MaterialWindowInsets.SetSystemBarsOverride(host.Window, new Thickness(59.5, 9.5, 62.5, 117.5)));
        Change(865000, "edge-to-edge", () => menu.UsePlatformInsets = false);
        Change(897000, "restored-bars", () => menu.UsePlatformInsets = true);
    }
}
