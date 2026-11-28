package parity

@ParitySuite("swipe-confirmation")
class SwipeConfirmationCases {
    @ParityScenario("motion") suspend fun capture(writer: CaptureWriter) = SwipeToDismissBoxCases().behavior(writer)
}
