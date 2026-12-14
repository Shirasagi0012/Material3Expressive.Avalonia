@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class, androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.ui.ExperimentalComposeUiApi::class)
@file:Suppress("INVISIBLE_MEMBER", "INVISIBLE_REFERENCE")
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.ui.unit.DpSize
import androidx.compose.runtime.*
import androidx.compose.ui.AbsoluteAlignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import androidx.compose.ui.window.PopupProperties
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

    @ParityScenario("menu")
    suspend fun menuLayout(writer: CaptureWriter) = popupLayout(writer, tooltip = false)

    @ParityScenario("tooltip")
    suspend fun tooltipLayout(writer: CaptureWriter) = popupLayout(writer, tooltip = true)

    private suspend fun popupLayout(writer: CaptureWriter, tooltip: Boolean) {
        val config = writer.readConfig<OverlayInsetsConfig>()
        var bars by mutableStateOf(PlatformInsets(left = 61, top = 79, right = 125, bottom = 49))
        var keyboard by mutableIntStateOf(0)
        val context = object : PlatformContext by PlatformContext.Empty() {
            override val windowInsets = object : PlatformWindowInsets {
                override val systemBars get() = bars
                override val ime get() = PlatformInsets(bottom = keyboard)
            }
        }
        ComposeHost(writer, 360, 260, context).use { host ->
            val content = Probe()
            var useBars by mutableStateOf(true)
            host.mount {
                CompositionLocalProvider(LocalLayoutDirection provides if (config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = AbsoluteAlignment.TopLeft) {
                        Box(Modifier.absoluteOffset(if (config.rtl) 324.dp else 12.dp, 80.dp).size(24.dp)) {
                            if (tooltip) {
                                TooltipBox(
                                    positionProvider = TooltipDefaults.rememberTooltipPositionProvider(TooltipAnchorPosition.Above, 4.dp),
                                    state = rememberTooltipState(initialIsVisible = true, isPersistent = true),
                                    tooltip = {
                                        PlainTooltip(modifier = content.modifier(), caretShape = TooltipDefaults.caretShape(DpSize(16.dp, 8.dp))) {
                                            Box(Modifier.size(64.dp, 8.dp).background(Color.Blue))
                                        }
                                    }
                                ) { Box(Modifier.size(24.dp)) }
                            } else {
                                DropdownMenuPopup(expanded = true, onDismissRequest = {},
                                    properties = PopupProperties(focusable = true, usePlatformInsets = useBars)) {
                                    Box(content.modifier().size(112.dp, 52.dp).background(Color.Blue))
                                }
                            }
                        }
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
            frames.advanceTo(800000)
            sample("bars")
            change(801000, "keyboard") { keyboard = 480 }
            val changed = PlatformInsets(left = 238, top = if (tooltip) 256 else 38, right = 250, bottom = 470)
            change(833000, "changed-bars") { bars = changed }
            change(865000, "edge-to-edge") { if (tooltip) bars = PlatformInsets.Zero else useBars = false }
            change(897000, "restored-bars") { if (tooltip) bars = changed else useBars = true }
        }
    }
}
