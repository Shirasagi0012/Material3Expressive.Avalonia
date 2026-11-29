package parity

@ParitySuite("carousel-raw-delta")
class CarouselRawDeltaCases {
    @ParityScenario("dynamic")
    suspend fun dynamic(writer: CaptureWriter) = CarouselCases().capture(writer)
}
