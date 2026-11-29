package parity

@ParitySuite("legacy-divider")
class LegacyDividerCases {
    @ParityScenario("static") suspend fun static(writer:CaptureWriter) = DividerCases().static(writer)
    @ParityScenario("changes") suspend fun changes(writer:CaptureWriter) = DividerCases().changes(writer)
}
