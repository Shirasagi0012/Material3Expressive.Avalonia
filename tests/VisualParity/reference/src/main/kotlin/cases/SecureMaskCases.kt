@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.input.*
import androidx.compose.material3.*
import androidx.compose.ui.*
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.input.key.*
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class SecureMaskConfig(val mask: String, val reveal: Boolean, val insertFirst: Boolean = false)

@ParitySuite("secure-mask")
class SecureMaskCases {
    @ParityScenario("navigation") suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<SecureMaskConfig>()
        ComposeHost(writer, 360, 144).use { host ->
            val state = if (c.insertFirst) TextFieldState("😀B", TextRange.Zero)
                else TextFieldState(if (c.reveal) "AB" else "A😀B")
            val requester = FocusRequester()
            val probe = Probe()
            var layout: TextLayoutResult? = null
            host.mount {
                val style = TextStyle(fontFamily = CaseDefaults.font(writer), fontSize = 16.sp, color = Color.Black,
                    lineHeight = 24.sp, letterSpacing = 0.sp)
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                    Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.Center) {
                        SecureTextField(state, probe.modifier().width(280.dp).focusRequester(requester), textStyle = style,
                            textObfuscationMode = if (c.reveal) TextObfuscationMode.RevealLastTyped else TextObfuscationMode.Hidden,
                            textObfuscationCharacter = c.mask.single(),
                            colors = TextFieldDefaults.colors(cursorColor = Color.Transparent),
                            onTextLayout = { get -> layout = get() })
                    }
                }
            }
            // Read the actual BasicTextField clipToBounds layer, independent of line metrics.
            fun viewport(): LayoutCoordinates {
                val clips = mutableListOf<LayoutCoordinates>()
                fun visit(node: Any) {
                    val outer = checkNotNull(field(checkNotNull(field(node, "nodes")), "outerCoordinator"))
                    for (part in generateSequence(outer) { field(it, "wrapped") }) {
                        val layer = field(part, "layer") ?: continue
                        if (ownedGraphicsLayer(layer).clip) clips.add(part as LayoutCoordinates)
                    }
                    layoutChildren(node).forEach(::visit)
                }
                visit(checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode")))
                return clips.single()
            }
            fun sample(id: String, time: Long) {
                host.frame(time)
                val line = checkNotNull(layout)
                val scale = ComposeHost.RenderScale.toDouble()
                val clip = viewport()
                val clipTop = clip.localToRoot(Offset.Zero).y / scale
                // CodepointTransformation emits one BMP character per input scalar in these cases.
                // The layout cursor uses a visual offset, the state selection retains UTF-16.
                val offset = state.text.toString().codePointCount(0, state.selection.end)
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("field", "secure-field", null, listOf(
                    text("display", line.layoutInput.text.text, "text", "secure-field.displayed-text"),
                    number("length", state.text.length.toDouble(), "utf16", definition = "secure-field.input-length"),
                    number("rawStart", state.selection.start.toDouble(), "utf16"),
                    number("rawEnd", state.selection.end.toDouble(), "utf16"),
                    number("lineWidth", (line.getLineRight(0) - line.getLineLeft(0)) / scale, "dip", definition = "text.advance-width"),
                    number("baseline", line.firstBaseline / scale, "dip", definition = "text.first-baseline"),
                    number("paragraphHeight", line.multiParagraph.height / scale, "dip", definition = "text.paragraph-height"),
                    number("height", line.size.height / scale, "dip", definition = "text.layout-height"),
                    number("lineBottom", line.getLineBottom(0) / scale, "dip", definition = "text.line-bottom"),
                    number("clipTop", clipTop, "dip", "scene", "geometry", "editor.viewport.top"),
                    number("clipBottom", clipTop + clip.size.height / scale, "dip", "scene", "geometry", "editor.viewport.bottom"),
                    number("caretX", line.getCursorRect(offset).left / scale, "dip", definition = "text.caret-left"))))))
            }
            fun press(id: String, time: Long, key: Key) {
                host.advanceTo(time)
                host.scene.sendKeyEvent(KeyEvent(key, KeyEventType.KeyDown))
                host.scene.sendKeyEvent(KeyEvent(key, KeyEventType.KeyUp))
                sample(id, time)
            }
            host.frame(0)
            requester.requestFocus()
            host.frame(0)
            host.advanceTo(16000)
            if (c.reveal) host.typeCharacter(if (c.insertFirst) 'f' else 'i')
            sample("input", 16000)
            if (c.insertFirst) {
                host.advanceTo(32000)
                state.edit { selection = TextRange(0, 1) }
                sample("direct-selection", 32000)
                host.advanceTo(48000)
                state.edit { selection = TextRange.Zero }
                sample("direct-start", 48000)
                press("delete", 64000, Key.Delete)
                return@use
            }
            press("left-1", 32000, Key.DirectionLeft)
            press("left-2", 48000, Key.DirectionLeft)
            press("right", 64000, Key.DirectionRight)
            host.advanceTo(80000)
            state.edit { selection = TextRange(0, 1) }
            sample("first-mask", 80000)
            host.advanceTo(96000)
            state.edit { selection = TextRange(1) }
            sample("before-delete", 96000)
            press("delete", 112000, Key.Delete)
        }
    }
}
