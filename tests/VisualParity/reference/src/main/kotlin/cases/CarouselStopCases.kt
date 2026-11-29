package parity

@ParitySuite("carousel-stop")
class CarouselStopCases {
    @ParityScenario("dynamic")
    suspend fun dynamic(writer: CaptureWriter) = CarouselCases().capture(writer)
}
