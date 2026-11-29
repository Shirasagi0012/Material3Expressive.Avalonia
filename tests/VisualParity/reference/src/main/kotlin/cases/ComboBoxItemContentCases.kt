package parity

@ParitySuite("combo-box-item-content")
class ComboBoxItemContentCases {
    @ParityScenario("row") suspend fun row(writer: CaptureWriter) = MenuCases().capture(writer, false)
    @ParityScenario("change") suspend fun change(writer: CaptureWriter) = MenuCases().capture(writer, true)
}
