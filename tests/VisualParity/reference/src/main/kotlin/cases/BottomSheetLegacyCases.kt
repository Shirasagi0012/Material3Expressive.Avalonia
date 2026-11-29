package parity

@ParitySuite("bottom-sheet-legacy")
class BottomSheetLegacyCases {
    @ParityScenario("static")
    suspend fun static(writer: CaptureWriter) = BottomSheetCases().static(writer)

    @ParityScenario("behavior")
    suspend fun behavior(writer: CaptureWriter) = BottomSheetCases().behavior(writer)
}
