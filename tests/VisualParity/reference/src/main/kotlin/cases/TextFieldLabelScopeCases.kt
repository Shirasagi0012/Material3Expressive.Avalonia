package parity

@ParitySuite("text-field-label-scope")
class TextFieldLabelScopeCases {
    @ParityScenario("source") suspend fun capture(writer:CaptureWriter) = TextFieldSourceCases().capture(writer)
}
