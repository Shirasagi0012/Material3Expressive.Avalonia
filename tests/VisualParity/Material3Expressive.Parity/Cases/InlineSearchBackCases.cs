namespace Material3Expressive.Parity;

[ParitySuite("inline-search-back")]
public sealed class InlineSearchBackCases
{
    public static IEnumerable<CaseData<InlineSearchBarConfig>> Gestures()
    {
        yield return new("cancel.left", "Cancel and return to the expanded bounds", new(true, Back: "cancel"));
        yield return new("commit.right", "Finish from the physical right edge", new(true, Back: "commit", Left: false));
        yield return new("commit.rtl", "Finish from the left edge in RTL with consumed insets", new(true, Rtl: true, Insets: true, Back: "commit"));
        yield return new("hold.cut", "Keep expansion after a back request with a cut shape", new(true, Cut: true, Back: "hold"));
    }

    [ParityScenario("gesture", Data = nameof(Gestures))]
    public Task Gesture(CaptureWriter writer) => new InlineSearchBarCases().Capture(writer);
}
