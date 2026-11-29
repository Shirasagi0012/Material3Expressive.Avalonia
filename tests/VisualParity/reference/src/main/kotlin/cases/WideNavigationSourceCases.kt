package parity

@ParitySuite("wide-navigation-source")
class WideNavigationSourceCases {
    @ParityScenario("source")
    suspend fun capture(writer: CaptureWriter) = NavigationSourceCases().capture(writer)
}
