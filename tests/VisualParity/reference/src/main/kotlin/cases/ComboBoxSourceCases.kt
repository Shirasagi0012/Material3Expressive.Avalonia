package parity

@ParitySuite("combo-box-item-source")
class ComboBoxSourceCases {
    @ParityScenario("feedback")
    suspend fun feedback(writer: CaptureWriter) = MenuInteractionSourceCases().behavior(writer)
}
