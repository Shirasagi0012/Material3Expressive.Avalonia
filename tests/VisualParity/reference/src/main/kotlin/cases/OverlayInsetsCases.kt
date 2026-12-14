@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.ui.ExperimentalComposeUiApi::class)
@file:Suppress("INVISIBLE_MEMBER", "INVISIBLE_REFERENCE")
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import kotlinx.serialization.Serializable

@Serializable data class OverlayInsetsConfig(val rtl: Boolean)

@ParitySuite("overlay-insets")
class OverlayInsetsCases {
    @ParityScenario("dialog")
    suspend fun dialogLayout(writer: CaptureWriter) {
        val config = writer.readConfig<OverlayInsetsConfig>()
        var keyboard by mutableIntStateOf(0)
        val context = object : PlatformContext by PlatformContext.Empty() {
            override val windowInsets = object : PlatformWindowInsets {
                override val systemBars = PlatformInsets(left = 61, top = 79, right = 125, bottom = 49)
                override val ime get() = PlatformInsets(bottom = keyboard)
            }
        }
        ComposeHost(writer, 360, 260, context).use { host ->
            val content = Probe()
            var useBars by mutableStateOf(true)
            var useKeyboard by mutableStateOf(true)
            host.mount {
                CompositionLocalProvider(LocalLayoutDirection provides if (config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    Box(Modifier.fillMaxSize().background(Color.White))
                    Dialog(onDismissRequest = {}, properties = DialogProperties(
                        usePlatformInsets = useBars, useSoftwareKeyboardInset = useKeyboard, animateTransition = false
                    )) {
                        Box(content.modifier().size(119.75.dp, 60.25.dp).background(Color.Blue))
                    }
                }
            }
            host.frame(-1000)
            host.frame(0)
            val frames = FrameGrid(host)
            fun sample(id: String) = writer.submit(host.snapshot(id, id, listOf(
                ProbePoint("content", "content", null, content.geometry().filter { it.name == "box" || it.name == "size" })
            )))
            fun change(time: Long, id: String, update: () -> Unit) {
                frames.advanceTo(time)
                update()
                writer.record(time, "mutation", id)
                host.draw()
                frames.advanceTo(time + 31000)
                sample(id)
            }
            sample("bars")
            change(1000, "keyboard") { keyboard = 293 }
            change(33000, "keyboard-only") { useBars = false }
            change(65000, "edge-to-edge") { useKeyboard = false }
            change(97000, "restored-bars") { useBars = true }
        }
    }
}
