using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record ListItemLongClickConfig(bool Segmented = false, string Mode = "click", string Action = "invoke");

[ParitySuite("list-item-long-click")]
public sealed class ListItemLongClickCases
{
    public static IEnumerable<CaseData<ListItemLongClickConfig>> Configurations()
    {
        foreach (var segmented in new[] { false, true })
        {
            var kind = segmented ? "segmented" : "standard";
            foreach (var mode in new[] { "click", "single", "multiple" })
            foreach (var action in new[] { "invoke", "disabled" })
                yield return new($"dynamic.{kind}.{mode}.{action}", "Invoke the named accessibility long-click action", new(segmented, mode, action));
            yield return new($"dynamic.{kind}.held-mode-change", "Switch to checked selection during a pointer hold",
                new(segmented, "click", "held-mode-change"));
            foreach (var action in new[] { "lifecycle", "mode-change", "no-label", "no-handler", "passive" })
                yield return new($"dynamic.{kind}.{action}", "Named long-click availability and callback changes", new(segmented, "click", action));
        }
    }

    [ParityScenario("behavior", Data = nameof(Configurations))]
    public async Task Behavior(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<ListItemLongClickConfig>();
        await using var host = new AvaloniaHost(writer, 320, 180, config.Action == "held-mode-change"
            ? new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess) : null);
        CaseDefaults.SetThemeColors(host, false);
        CaseDefaults.SetColorRoles(host, false,
            Sys.Color.Surface, Sys.Color.TertiaryContainer, Sys.Color.OnTertiaryContainer);
        ListItem item = config.Segmented ? new SegmentedListItem() : new ListItem();
        if (config.Action == "held-mode-change") item.InteractionSource = new MaterialInteractionSource();
        item.Width = 280;
        item.HorizontalAlignment = HorizontalAlignment.Center;
        item.VerticalAlignment = VerticalAlignment.Center;
        item.InteractionMode = config.Action == "passive" ? ListItemInteractionMode.None : config.Mode switch
        {
            "single" => ListItemInteractionMode.SingleSelection,
            "multiple" => ListItemInteractionMode.MultipleSelection,
            _ => ListItemInteractionMode.Click
        };
        item.IsInteractionEnabled = config.Action != "disabled";
        item.LongClickLabel = config.Action == "no-label" ? null : "More actions";
        item.Content = new Marker();
        var longClicks = 0;
        var clicks = 0;
        var requests = 0;
        EventHandler callback = (_, _) =>
        {
            longClicks++;
            if (config.Action is "mode-change" or "held-mode-change")
            {
                item.InteractionMode = ListItemInteractionMode.MultipleSelection;
                item.IsChecked = true;
            }
        };
        if (config.Action != "no-handler") item.LongClick += callback;
        item.Click += (_, _) => clicks++;
        item.CheckedChangeRequested += (_, _) => requests++;
        host.Mount(new Grid { Children = { item } });
        host.Frame(-1000);
        host.Frame(0);
        var peer = ControlAutomationPeer.CreatePeerForElement(item)!;
        AutomationPeer? Action() => peer.GetChildren().SingleOrDefault(p => p.GetAutomationId() == "ListItem.LongClick");
        ProbePoint[] Measure()
        {
            var action = Action();
            return [new("item", "list-item", null,
            [..AvaloniaMeasurements.Geometry(item, host.Window).Where(m => m.Name is "box" or "size"),
                ..config.Action == "held-mode-change" ? new[] { Measurement.Flag("hovered",
                    item.Interactions.HasFlag(InteractionState.Hovered), definition: "list-item.hovered") } : [],
                Measurement.Flag("hasNamedAction", action is not null, definition: "list-item.named-long-click-present"),
                Measurement.Flag("actionEnabled", action?.IsEnabled() == true, definition: "list-item.named-long-click-enabled"),
                Measurement.Text("label", action?.GetName() ?? "", definition: "list-item.named-long-click-label"),
                Measurement.Numeric("longClicks", longClicks, "count", definition: "list-item.long-clicks"),
                Measurement.Numeric("clicks", clicks, "count", definition: "list-item.clicks"),
                Measurement.Numeric("requests", requests, "count", definition: "list-item.checked-requests"),
                Measurement.Flag("selected", item.Selected, definition: "list-item.selected")])];
        }
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, Measure()));
        void Change(long time, string id, Action mutation)
        {
            host.AdvanceWithFrames(time);
            mutation();
            writer.Record(time, "mutation", id);
            host.Draw();
        }
        void At(long time) { host.AdvanceWithFrames(time); host.Draw(); Sample($"time-{time}"); }
        void Invoke() { if (Action() is IInvokeProvider action) action.Invoke(); }
        Sample("initial");
        if (config.Action == "held-mode-change")
        {
            void Input(long time, string action)
            {
                host.AdvanceWithFrames(time);
                host.Input(action, new Point(160, 90));
                host.Draw();
                host.Frame(time);
            }
            Input(1000, "move"); Input(2000, "down");
            At(16000); At(496000); At(501000); At(502000); At(512000); At(544000);
            Input(545000, "up"); At(560000); At(720000);
            Input(721000, "down"); Sample("pressed-again"); At(736000); Input(737000, "up"); Sample("released-again"); At(752000); At(1152000);
            return;
        }
        // Invoke the actual provider even for a disabled row. Core's raw semantics callback
        // does not guard Disabled; the native provider does. Keep this difference observable.
        Change(1000, "invoke-long-click", Invoke);
        At(16000); At(64000); At(160000);
        if (config.Action == "lifecycle")
        {
            Change(161000, "rename", () => item.LongClickLabel = "Archive"); At(176000);
            Change(177000, "remove-handler", () => item.LongClick -= callback); At(192000);
            Change(193000, "invoke-absent", Invoke); At(208000);
            Change(209000, "restore-handler", () => item.LongClick += callback); At(224000);
            Change(225000, "invoke-restored", Invoke); At(240000);
            Change(241000, "remove-label", () => item.LongClickLabel = null); At(256000);
        }
        At(400000);
    }

    private sealed class Marker : Control
    {
        static Marker() => AffectsRender<Marker>(TextElement.ForegroundProperty);
        protected override Size MeasureOverride(Size availableSize) => new(64, 24);
        public override void Render(DrawingContext context) => context.DrawRectangle(TextElement.GetForeground(this), null, new Rect(Bounds.Size));
    }
}
