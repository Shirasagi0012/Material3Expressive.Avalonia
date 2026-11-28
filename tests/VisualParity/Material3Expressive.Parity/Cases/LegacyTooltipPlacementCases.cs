using Material3Expressive.Components;

namespace Material3Expressive.Parity;

[ParitySuite("legacy-tooltip-placement")]
public sealed class LegacyTooltipPlacementCases
{
    public static IEnumerable<CaseData<TooltipBoxConfig>> Configurations()
    {
        foreach (var placement in Enum.GetNames<LegacyTooltipPlacement>())
        {
            var rich = placement == nameof(LegacyTooltipPlacement.Rich);
            foreach (var (x, y, rtl) in new[] { (99, 116, false), (1, 2, false), (231, 112, true) })
                yield return new($"{placement.ToLowerInvariant()}.{x}-{y}", "Legacy tooltip near window edge",
                    new(X: x, Y: y, Rtl: rtl, Rich: rich, Caret: true, Spacing: 4.25, LegacyPlacement: placement));
            yield return new($"{placement.ToLowerInvariant()}.resize", "Move and resize visible legacy tooltip",
                new(Action: "resize", Rich: rich, Caret: true, LegacyPlacement: placement));
        }
    }

    [ParityScenario("placement", Data = nameof(Configurations))]
    public Task Capture(CaptureWriter writer) => TooltipBoxCases.Capture(writer,
        writer.Metadata.ReadConfig<TooltipBoxConfig>().Action != "none");
}
