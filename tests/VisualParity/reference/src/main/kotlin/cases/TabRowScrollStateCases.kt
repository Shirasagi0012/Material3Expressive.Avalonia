@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.ScrollState
import androidx.compose.runtime.rememberCoroutineScope
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.CoroutineStart
import kotlinx.coroutines.launch

@ParitySuite("tab-row-scroll-state")
class TabRowScrollStateCases {
    @ParityScenario("scroll")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<TabRowConfig>()
        ComposeHost(writer, 384, 180).use { host ->
            val scene = TabRowCases.TabScene(config)
            var state = ScrollState(0)
            scene.externalScrollState = state
            lateinit var scope: CoroutineScope
            host.mount {
                scope = rememberCoroutineScope()
                scene.Content()
            }
            host.frame(-1000)
            host.frame(0)
            var next = 16000L
            fun at(time: Long, id: String, action: (() -> Unit)? = null) {
                while (next <= time) { host.frame(next); next += 16000 }
                host.advanceTo(time)
                if (action != null) {
                    action()
                    writer.record(time, "mutation", id)
                    host.draw()
                }
                writer.submit(host.snapshot(id, id, listOf(
                    ProbePoint("scroll", "scroll", null, listOf(
                        number("value", state.value.toDouble(), "px"), number("maximum", state.maxValue.toDouble(), "px"),
                        number("viewport", state.viewportSize.toDouble(), "px"), number("selected", scene.selected.toDouble(), "index"))),
                    ProbePoint("tab", "tab", null, scene.tabs[2].geometry().filter { it.name == "box" || it.name == "size" }))))
            }
            fun jump(value: Int) { scope.launch(start = CoroutineStart.UNDISPATCHED) { state.scrollTo(value) } }
            at(0, "initial")
            if (config.action == "jump") {
                at(1000, "jump") { jump(301) }
                at(17000, "past-end") { jump(4500) }
                at(33000, "grow") { scene.width = 300.0 }
                at(48000, "after-grow-frame")
                at(49000, "past-start") { jump(-400) }
            } else {
                at(1000, "start") { scope.launch(start = CoroutineStart.UNDISPATCHED) { state.animateScrollTo(680) } }
                at(32000, "moving")
                at(64000, "before-interrupt")
                if (config.action == "replace")
                    at(65000, "replace") { state = ScrollState(180); scene.externalScrollState = state }
                else
                    at(65000, "jump") { jump(193) }
                at(96000, "after-interrupt")
                at(800000, "late")
            }
        }
    }
}
