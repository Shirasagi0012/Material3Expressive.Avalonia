package parity

@ParitySuite("scroll-indicator-state")
class ScrollIndicatorStateCases {
    @ParityScenario("metrics")
    suspend fun metrics(writer: CaptureWriter) = NonInteractiveScrollBarCases().dynamic(writer)
}
