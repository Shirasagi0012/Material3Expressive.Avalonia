using Material3Expressive.Components;

namespace Material3Expressive.Parity;

[ParitySuite("navigation-drawer-back")]
public sealed class NavigationDrawerBackCases
{
    public static IEnumerable<CaseData<NavigationDrawerConfig>> Configurations()
    {
        foreach (var kind in new[] { "modal", "dismissible" })
        foreach (var rtl in new[] { false, true })
        foreach (var edge in new[] { "left", "right" })
            yield return new($"{kind}.{(rtl ? "rtl" : "ltr")}.{edge}", "Back progress, cancellation and completion",
                new(kind, Rtl: rtl, Action: edge));
    }

    [ParityScenario("progress", Data = nameof(Configurations))]
    public async Task Progress(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<NavigationDrawerConfig>();
        await using var host = new AvaloniaHost(writer, c.HostWidth, 320);
        var scene = new NavigationDrawerCases.Scene(host, c);
        var sheet = (DismissibleDrawerSheet)scene.Sheet;
        host.Mount(scene.Root); host.Frame(-1000); host.Frame(0);
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, scene.Measure()));
        void Change(long time, string id, Action action)
        {
            host.AdvanceTo(time); action(); writer.Record(time, "back", id); host.Draw(); host.Frame(time); Sample(id);
        }
        void Move(float value)
        {
            if (!sheet.TryUpdateBackProgress(value, c.Action == "left")) throw new InvalidOperationException("Open sheet rejected back progress.");
        }
        Sample("initial");
        Change(16000, "begin", () => Move(0));
        Change(32000, "quarter", () => Move(.25f));
        Change(48000, "full", () => Move(1));
        Change(64000, "cancel", () => _ = sheet.CancelBackProgressAsync());
        for (var time = 80000; time <= 656000; time += 16000) host.Frame(time);
        Sample("cancel-settled");
        Change(672000, "reopen", () => _ = scene.State.SnapToAsync(DrawerValue.Open));
        Change(688000, "restart", () => Move(0));
        Change(704000, "half", () => Move(.5f));
        Change(720000, "complete", () => _ = sheet.CompleteBackProgressAsync());
        for (var time = 736000; time <= 1248000; time += 16000)
        {
            host.Frame(time);
            if (time is 752000 or 816000 or 1248000) Sample($"closing-{time}");
        }
    }
}
