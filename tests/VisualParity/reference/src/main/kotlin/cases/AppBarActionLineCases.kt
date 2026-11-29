package parity

@ParitySuite("appbar-action-lines")
class AppBarActionLineCases {
    @ParityScenario("layout")
    suspend fun capture(writer: CaptureWriter) = AppBarWeightCases().capture(writer)
}
