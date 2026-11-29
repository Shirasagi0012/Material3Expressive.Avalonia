using Material3Expressive.Components;

namespace Material3Expressive.Parity;

[ParitySuite("carousel-raw-delta")]
public sealed class CarouselRawDeltaCases
{
    public static IEnumerable<CaseData<CarouselConfig>> Configurations()
    {
        foreach (var variant in Enum.GetNames<CarouselVariant>())
        foreach (var rtl in new[] { false, true })
        foreach (var action in new[] { "raw-bounds", "raw-animation" })
            yield return new($"{variant.ToLowerInvariant()}.{(rtl ? "rtl" : "ltr")}.{action}", "Raw consumption and scroll ownership",
                new(variant, rtl, Item: 2, Action: action));
    }

    [ParityScenario("dynamic", Data = nameof(Configurations))]
    public Task Dynamic(CaptureWriter writer) => CarouselCases.Capture(writer);
}
