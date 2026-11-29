package parity

@ParitySuite("text-field-indicator-line")
class TextFieldIndicatorLineCases {
    @ParityScenario("container") suspend fun capture(writer:CaptureWriter) = TextFieldContainerCases().capture(writer)
}
