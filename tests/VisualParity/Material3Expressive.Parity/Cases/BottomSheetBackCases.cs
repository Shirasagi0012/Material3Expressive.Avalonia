namespace Material3Expressive.Parity;

[ParitySuite("bottom-sheet-back")]
public sealed class BottomSheetBackCases
{
    public static IEnumerable<CaseData<BottomSheetConfig>> Gestures()
    {
        foreach (var modal in new[] { false, true })
        {
            var kind = modal ? "modal" : "inline";
            yield return new($"{kind}.partial", "Cancel and then commit to the partial anchor", new(Modal: modal, Action: "back-progress"));
            yield return new($"{kind}.dismiss", "Keep preview scale while hiding", new(Initial: "PartiallyExpanded", Modal: modal, Action: "back-progress"));
            yield return new($"{kind}.rtl-insets", "Compensate content inside asymmetric insets", new(Modal: modal, Rtl: true, Insets: true, Action: "back-progress"));
        }
        yield return new("inline.small", "Clamp both scale distances to a small surface", new(MaxWidth: 32, ContentHeight: 18,
            Handle: false, Partial: false, Action: "back-progress"));
        yield return new("inline.veto", "Observe a rejected hide after a completed gesture", new(Partial: false, Veto: true, Action: "back-progress"));
    }

    [ParityScenario("gesture", Data = nameof(Gestures))]
    public Task Gesture(CaptureWriter writer) => new BottomSheetCases().Behavior(writer);
}
