namespace Material3Expressive.Parity;

[ParitySuite("swipe-confirmation")]
public sealed class SwipeConfirmationCases
{
    public static IEnumerable<CaseData<SwipeToDismissConfig>> Configurations()
    {
        foreach (var (action, veto) in new[] { ("snap", "EndToStart"), ("dismiss", "StartToEnd"),
            ("drag-fast", "StartToEnd"), ("drag-fast", "none"), ("drag-return", "none"), ("drag", "StartToEnd") })
        foreach (var rtl in new[] { false, true })
            yield return new($"{action}.{veto.ToLowerInvariant()}.{(rtl ? "rtl" : "ltr")}",
                "Confirmation with programmatic or gesture-driven state", new(Rtl: rtl, Action: action, Veto: veto));
    }

    [ParityScenario("motion", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new SwipeToDismissBoxCases().Behavior(writer);
}
