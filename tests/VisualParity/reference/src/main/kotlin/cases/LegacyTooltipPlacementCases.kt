package parity

@ParitySuite("legacy-tooltip-placement")
class LegacyTooltipPlacementCases {
    @ParityScenario("placement") suspend fun capture(writer: CaptureWriter) =
        TooltipBoxCases().capture(writer, writer.readConfig<TooltipBoxConfig>().action != "none")
}
