package parity

@ParitySuite("carousel-distance")
class CarouselDistanceCases {
    @ParityScenario("dynamic")
    suspend fun dynamic(writer: CaptureWriter) = CarouselCases().capture(writer)
}
