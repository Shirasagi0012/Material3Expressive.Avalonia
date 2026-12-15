using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Rendering;
using static Material3Expressive.Tokens.MaterialTokens;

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

    public static IEnumerable<CaseData<OverlayInsetsConfig>> Tooltips()
    {
        foreach (var rtl in new[] { false, true })
            yield return new($"tooltip.{(rtl ? "rtl" : "ltr")}", "Tooltip and caret at system bar edges", new(rtl));
    }

    [ParityScenario("menu", Data = nameof(Menus))]
    public Task MenuLayout(CaptureWriter writer) => PopupLayout(writer, tooltip: false);

    [ParityScenario("tooltip", Data = nameof(Tooltips))]
    public Task TooltipLayout(CaptureWriter writer) => PopupLayout(writer, tooltip: true);

    private static async Task PopupLayout(CaptureWriter writer, bool tooltip)
    {
        var config = writer.Metadata.ReadConfig<OverlayInsetsConfig>();
        await using var host = new AvaloniaHost(writer, 360, 260);
        host.UsePopupLayer();
        MaterialWindowInsets.SetSystemBarsOverride(host.Window, new Thickness(15.25, 19.75, 31.25, 12.25));
        var anchor = new Border { Width = 24, Height = 24 };
        var direction = config.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var page = new Canvas { Background = Brushes.White };
        Control content;
        DropdownMenuPopup? menu = null;
        if (tooltip)
        {
            CaseDefaults.SetColorRoles(host, false, Sys.Color.InverseSurface, Sys.Color.InverseOnSurface);
            content = new PlainTooltip
            {
                CaretSize = new Size(16, 8), Content = new Border { Width = 64, Height = 8, Background = Brushes.Blue }
            };
            page.Children.Add(new TooltipBox
            {
                FlowDirection = direction, Spacing = 4, Tooltip = content, Content = anchor,
                State = new(initialIsVisible: true, isPersistent: true, mutatorMutex: new())
            });
        }
        else
        {
            content = new Border { Width = 112, Height = 52, Background = Brushes.Blue };
            menu = new DropdownMenuPopup { PlacementTarget = anchor, FlowDirection = direction, IsOpen = true, Items = { content } };
            page.Children.Add(anchor);
            page.Children.Add(menu);
        }
        Canvas.SetLeft(page.Children[0], config.Rtl ? 324 : 12);
        Canvas.SetTop(page.Children[0], 80);
        host.Mount(page);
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
        var changed = new Thickness(59.5, tooltip ? 64 : 9.5, 62.5, 117.5);
        Change(833000, "changed-bars", () => MaterialWindowInsets.SetSystemBarsOverride(host.Window, changed));
        Change(865000, "edge-to-edge", () => UseBars(false));
        Change(897000, "restored-bars", () => UseBars(true));

        void UseBars(bool use)
        {
            if (menu is not null) menu.UsePlatformInsets = use;
            else MaterialWindowInsets.SetSystemBarsOverride(host.Window, use ? changed : default(Thickness));
        }
    }
}
