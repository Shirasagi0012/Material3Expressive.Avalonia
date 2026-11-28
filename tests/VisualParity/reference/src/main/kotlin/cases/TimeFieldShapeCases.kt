package parity

@ParitySuite("time-field-shape")
class TimeFieldShapeCases {
    @ParityScenario("fields")
    suspend fun fields(writer: CaptureWriter) = TimePickerCases().static(writer)
}
