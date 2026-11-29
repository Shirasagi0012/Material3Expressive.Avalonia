namespace Material3Expressive.Parity;

[ParitySuite("scroll-indicator-state")]
public sealed class ScrollIndicatorStateCases
{
    public static IEnumerable<CaseData<NonInteractiveScrollBarConfig>> States()
    {
        foreach (var horizontal in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        foreach (var fade in new[] { false, true })
            yield return new($"{(horizontal ? "horizontal" : "vertical")}.{(rtl ? "rtl" : "ltr")}.{(fade ? "fade" : "static")}",
                "Fractional DIP metrics supplied in physical pixels",
                new(Horizontal: horizontal, Rtl: rtl, Offset: 90.25, Content: 600.75, Viewport: 120.25,
                    Fade: fade, Action: fade ? "pixel-scroll" : "none"));
    }

    [ParityScenario("metrics", Data = nameof(States))]
    public Task Metrics(CaptureWriter writer) => NonInteractiveScrollBarCases.Capture(writer, pixelState: true);
}
