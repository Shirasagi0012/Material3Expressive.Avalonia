package parity

@ParitySuite("drawer-custom-motion")
class DrawerMotionCases {
    @ParityScenario("motion") suspend fun capture(writer: CaptureWriter) = NavigationDrawerCases().behavior(writer)
}
