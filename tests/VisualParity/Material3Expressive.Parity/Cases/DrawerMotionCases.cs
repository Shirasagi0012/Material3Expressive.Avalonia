namespace Material3Expressive.Parity;

[ParitySuite("drawer-custom-motion")]
public sealed class DrawerMotionCases
{
    public static IEnumerable<CaseData<NavigationDrawerConfig>> Configurations()
    {
        foreach (var (kind, rtl) in new[] { ("modal", false), ("dismissible", true) })
        foreach (var action in new[] { "custom-tween", "custom-reverse", "custom-resize", "custom-spring" })
            yield return new($"{kind}.{action}", "Caller-specified drawer motion", new(kind, Open: false, Rtl: rtl, Action: action));
    }

    [ParityScenario("motion", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => new NavigationDrawerCases().Behavior(writer);
}
