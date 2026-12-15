@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.*
import androidx.compose.ui.text.*
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class TextLinkConfig(val action: String)

@ParitySuite("text-link")
class TextLinkCases {
    @ParityScenario("interaction")
    suspend fun capture(writer: CaptureWriter) {
        val action = writer.readConfig<TextLinkConfig>().action
        var width by mutableIntStateOf(150)
        var clicks = 0
        var uriClicks = 0
        var result: TextLayoutResult? = null
        val annotated = buildAnnotatedString {
            append("Start ")
            val styles = if (action.startsWith("custom")) TextLinkStyles(
                style = SpanStyle(color = Color.Blue), focusedStyle = SpanStyle(color = Color(0xff008000)),
                hoveredStyle = SpanStyle(color = Color.Red), pressedStyle = SpanStyle(color = Color(0xff800080))) else null
            withLink(LinkAnnotation.Clickable("guide", styles) { clicks++ }) { append("read\nmore") }
            append(" and ")
            withLink(LinkAnnotation.Url("https://example.invalid", linkInteractionListener = { uriClicks++ })) { append("help") }
        }
        ComposeHost(writer, 180, 76).use { host ->
            host.mount {
                val font = remember { CaseDefaults.font(writer) }
                MaterialTheme(colorScheme = lightColorScheme()) {
                    Box(Modifier.fillMaxSize().background(Color.White)) {
                        Text(annotated, Modifier.width(width.dp), maxLines = if (action == "ellipsis") 1 else 3,
                            overflow = TextOverflow.Ellipsis,
                            style = TextStyle(fontFamily = font, fontSize = 16.sp, letterSpacing = 0.sp, color = Color.Black),
                            onTextLayout = { result = it })
                    }
                }
            }
            host.frame(-1000)
            host.frame(0)
            fun sample(id: String) {
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("links", "text", null, listOf(
                    number("actions", clicks.toDouble(), "count", definition = "text-link.action-activations"),
                    number("uri-actions", uriClicks.toDouble(), "count", definition = "text-link.uri-activations"),
                    number("lines", checkNotNull(result).lineCount.toDouble(), "count", definition = "text.lineCount"))))))
            }
            fun pointer(time: Long, op: String, x: Int, y: Int, id: String) {
                host.advanceTo(time)
                host.input(op, Offset(x.toFloat(), y.toFloat()))
                host.frame(time)
                sample(id)
            }
            fun keyInput(time: Long, key: Key, down: Boolean, id: String) {
                host.advanceTo(time)
                host.scene.sendKeyEvent(KeyEvent(key, if (down) KeyEventType.KeyDown else KeyEventType.KeyUp))
                host.scheduler.runCurrent()
                writer.record(time, "input", id)
                host.frame(time)
                sample(id)
            }
            sample("initial")
            if (action == "custom-warm" || action == "custom-first-press") {
                host.frame(5000)
                host.frame(10000)
                pointer(16000, if (action == "custom-warm") "move" else "down", 46, 8, "first")
                host.frame(32000)
                sample("idle")
                pointer(48000, if (action == "custom-warm") "move" else "up", 46, 8, "next")
                pointer(64000, "move", 8, 8, "leave")
            } else if (action == "custom-hover") {
                pointer(16000, "move", 46, 8, "enter")
                host.frame(32000)
                sample("idle")
                pointer(48000, "move", 47, 8, "inside")
                host.frame(64000)
                sample("inside-idle")
                pointer(80000, "move", 8, 8, "leave")
                pointer(96000, "move", 46, 8, "reenter")
                host.frame(112000)
                sample("reenter-idle")
                pointer(128000, "down", 46, 8, "press")
                pointer(144000, "up", 46, 8, "release")
                pointer(160000, "move", 8, 8, "leave-after-click")
                keyInput(176000, Key.Tab, true, "tab-down")
                keyInput(192000, Key.Tab, false, "tab-up")
            } else if (action == "custom-keys") {
                keyInput(16000, Key.Tab, true, "tab")
                keyInput(32000, Key.Tab, false, "focused")
                keyInput(48000, Key.Enter, true, "enter-down")
                keyInput(64000, Key.Spacebar, true, "space-down")
                keyInput(80000, Key.Enter, false, "enter-up")
                keyInput(96000, Key.Spacebar, false, "space-up")
                pointer(112000, "move", 46, 8, "move-on-focus")
                host.frame(128000)
                sample("hover-focused")
                pointer(144000, "down", 8, 8, "pointer-mode")
                pointer(160000, "up", 8, 8, "pointer-up")
            } else if (action == "keyboard") {
                keyInput(16000, Key.Tab, true, "tab-down")
                keyInput(32000, Key.Tab, false, "tab-up")
                keyInput(48000, Key.Enter, true, "enter-down")
                keyInput(64000, Key.Enter, false, "enter-up")
                keyInput(80000, Key.Tab, true, "next-down")
                keyInput(96000, Key.Tab, false, "next-up")
                keyInput(112000, Key.Spacebar, true, "space-down")
                keyInput(128000, Key.Spacebar, false, "space-up")
            } else {
                pointer(16000, "move", 46, 8, "hover")
                pointer(32000, "down", 46, 8, "press")
                pointer(48000, "up", 46, 8, "release")
                pointer(64000, "down", 8, 8, "gap-down")
                pointer(80000, "up", 8, 8, "gap-up")
                pointer(96000, "down", 16, 26, "continuation-down")
                pointer(112000, "up", 16, 26, "continuation-up")
                pointer(128000, "down", 89, 26, "uri-down")
                pointer(144000, "up", 89, 26, "uri-up")
                host.advanceTo(160000)
                width = 50
                writer.record(160000, "mutation", "narrow")
                host.frame(160000)
                sample("narrow")
            }
        }
    }
}
