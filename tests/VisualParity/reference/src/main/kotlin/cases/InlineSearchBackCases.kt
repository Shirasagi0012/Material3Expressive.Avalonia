package parity

@ParitySuite("inline-search-back")
class InlineSearchBackCases {
    @ParityScenario("gesture")
    suspend fun gesture(writer: CaptureWriter) = InlineSearchBarCases().capture(writer)
}
