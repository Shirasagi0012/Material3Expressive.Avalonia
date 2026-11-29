using Material3Expressive.Components;

namespace Material3Expressive.Parity;

[ParitySuite("carousel-stop")]
public sealed class CarouselStopCases
{
    public static IEnumerable<CaseData<CarouselConfig>> Configurations()
    {
        foreach (var rtl in new[] { false, true })
        foreach (var action in new[] { "distance-stop", "touch-stop-default", "touch-stop-user", "wheel-stop-default", "wheel-stop-user" })
            yield return new($"{(rtl ? "rtl" : "ltr")}.{action}", "Stop priority during animation, touch or wheel scroll",
                new(nameof(CarouselVariant.MultiBrowse), rtl, Item: 2, Action: action));
    }

    [ParityScenario("dynamic", Data = nameof(Configurations))]
    public Task Dynamic(CaptureWriter writer) => CarouselCases.Capture(writer);
}
