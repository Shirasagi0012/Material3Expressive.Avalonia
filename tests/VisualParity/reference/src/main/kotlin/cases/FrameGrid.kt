package parity

/** The regular ticks a scenario requests, independent of explicit input frames. */
internal class FrameGrid(private val host: ComposeHost) {
    private companion object { const val IntervalUs = 16_000L }

    var nextFrameUs = IntervalUs
        private set

    fun advanceTo(time: Long) {
        while (nextFrameUs <= time) {
            host.frame(nextFrameUs)
            nextFrameUs += IntervalUs
        }
        host.advanceTo(time)
    }

    // A passive wait advances only logical time. Resume at the next zero-aligned tick.
    fun skipElapsedFrames() {
        nextFrameUs = (host.timeUs / IntervalUs + 1) * IntervalUs
    }
}
