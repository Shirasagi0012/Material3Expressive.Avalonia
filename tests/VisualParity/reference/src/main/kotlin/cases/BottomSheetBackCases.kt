package parity

@ParitySuite("bottom-sheet-back")
class BottomSheetBackCases {
    @ParityScenario("gesture")
    suspend fun gesture(writer: CaptureWriter) = BottomSheetCases().behavior(writer)
}
