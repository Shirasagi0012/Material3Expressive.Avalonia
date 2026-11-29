using Material3Expressive.Components;

namespace Material3Expressive.Parity;

[ParitySuite("carousel-distance")]
public sealed class CarouselDistanceCases
{
    public static IEnumerable<CaseData<CarouselConfig>> Configurations()
    {
        foreach (var variant in Enum.GetNames<CarouselVariant>())
        foreach (var rtl in new[] { false, true })
        foreach (var action in new[] { "distance-instant", "distance-end", "distance-reverse" })
            yield return new($"{variant.ToLowerInvariant()}.{(rtl ? "rtl" : "ltr")}.{action}", "Immediate and animated distance consumption",
                new(variant, rtl, Item: 2, Action: action));
    }

    [ParityScenario("dynamic", Data = nameof(Configurations))]
    public Task Dynamic(CaptureWriter writer) => CarouselCases.Capture(writer);
}
