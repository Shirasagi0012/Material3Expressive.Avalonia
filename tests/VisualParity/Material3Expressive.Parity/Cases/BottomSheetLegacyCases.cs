namespace Material3Expressive.Parity;

[ParitySuite("bottom-sheet-legacy")]
public sealed class BottomSheetLegacyCases
{
    public static IEnumerable<CaseData<BottomSheetConfig>> Geometry()
    {
        // A handle contributes 48 DIP, making 192 DIP of content exactly half of this host.
        foreach (var modal in new[] { false, true })
        foreach (var height in new[] { 191d, 192d, 193d })
            yield return new($"{(modal ? "modal" : "plain")}.height-{height}", "Measured height at half-host boundary",
                new(Initial: "PartiallyExpanded", ContentHeight: height, Modal: modal, Legacy: true));
        yield return new("empty", "No visible anchor", new(Initial: "PartiallyExpanded", ContentHeight: 0, Handle: false, Legacy: true));
        yield return new("skip-partial", "Tall sheet without partial value", new(Partial: false, Legacy: true));
        yield return new("scaffold", "Standard sheet retains independent peek anchor",
            new(Initial: "PartiallyExpanded", ContentHeight: 80, Scaffold: true, Legacy: true));
    }

    public static IEnumerable<CaseData<BottomSheetConfig>> Changes()
    {
        foreach (var height in new[] { 80d, 320d })
            yield return new($"show.height-{height}", "Show chooses an available stop", new(Initial: "Hidden", ContentHeight: height, Action: "show", Legacy: true));
        yield return new("modal.auto-show", "Short modal opens directly to expanded",
            new(Initial: "Hidden", ContentHeight: 80, Action: "auto-show", Modal: true, Legacy: true));
        yield return new("grow", "Expanded short sheet gains a partial stop",
            new(Initial: "PartiallyExpanded", ContentHeight: 80, Action: "grow", Legacy: true));
        yield return new("resize", "Shrinking during show removes its target stop",
            new(Initial: "Hidden", Action: "resize", Legacy: true));
    }

    [ParityScenario("static", Data = nameof(Geometry))]
    public Task Static(CaptureWriter writer) => new BottomSheetCases().Static(writer);

    [ParityScenario("behavior", Data = nameof(Changes))]
    public Task Behavior(CaptureWriter writer) => new BottomSheetCases().Behavior(writer);
}
