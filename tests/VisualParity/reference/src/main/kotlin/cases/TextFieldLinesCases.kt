@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.input.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.focus.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.*
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class FieldLinesConfig(val search: Boolean)
@ParitySuite("text-field-lines")
class TextFieldLinesCases {
    @ParityScenario("lines") suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<FieldLinesConfig>()
        var state by mutableStateOf(TextFieldState("a\r\nb\nc"))
        var limits by mutableStateOf(if (c.search) TextFieldLineLimits.SingleLine else TextFieldLineLimits.Default)
        var submits = 0
        val focus = FocusRequester()
        val probe = Probe()
        ComposeHost(writer, 400, 220).use { host ->
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                    Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.Center) {
                        val mod = probe.modifier().width(360.dp).focusRequester(focus)
                        if (c.search) SearchBarDefaults.InputField(state, rememberSearchBarState(), { submits++ },
                            modifier = mod, lineLimits = limits)
                        else TextField(state = state, modifier = mod, lineLimits = limits)
                    }
                }
            }
            for (frame in 0..18) {
                val time = frame * 16000L
                host.advanceTo(time)
                when (frame) {
                    2 -> focus.requestFocus()
                    4 -> limits = TextFieldLineLimits.MultiLine(2, 3)
                    6, 14 -> {
                        host.scene.sendKeyEvent(KeyEvent(Key.Enter, KeyEventType.KeyDown))
                        host.scene.sendKeyEvent(KeyEvent(Key.Enter, KeyEventType.KeyUp))
                    }
                    8 -> state.setTextAndPlaceCursorAtEnd("1\n2\n3\n4\n5")
                    10 -> limits = TextFieldLineLimits.SingleLine
                    12 -> state.setTextAndPlaceCursorAtEnd("x\r\ny\n")
                    16 -> state = TextFieldState("r\ns", androidx.compose.ui.text.TextRange(1))
                }
                host.frame(time)
                if (frame % 2 != 0) continue
                val fields = probe.geometry().filter { it.name == "box" } + listOf(text("raw", state.text.toString(), "text", "editor.text"),
                    number("caret", state.selection.end.toDouble(), "utf16"), number("submits", submits.toDouble(), "count"))
                writer.submit(host.snapshot("frame-$frame", "frame-$frame", listOf(ProbePoint("field", "editor", null, fields))))
            }
        }
    }
}
