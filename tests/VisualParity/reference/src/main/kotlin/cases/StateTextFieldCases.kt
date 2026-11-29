@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class)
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
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class StateTextConfig(val outlined: Boolean)

@ParitySuite("state-text-field")
class StateTextFieldCases {
    @ParityScenario("edit")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<StateTextConfig>()
        var state by mutableStateOf(TextFieldState("draft", TextRange(4, 1)))
        val requester = FocusRequester()
        var focused = false
        ComposeHost(writer, 360, 144).use { host ->
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                    Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.Center) {
                        val modifier = Modifier.width(280.dp).focusRequester(requester).onFocusChanged { focused = it.isFocused }
                        if (c.outlined) OutlinedTextField(state = state, modifier = modifier, lineLimits = TextFieldLineLimits.SingleLine)
                        else TextField(state = state, modifier = modifier, lineLimits = TextFieldLineLimits.SingleLine)
                    }
                }
            }
            for (frame in 0..32) {
                val time = frame * 16000L
                host.advanceTo(time)
                when (frame) {
                    2 -> requester.requestFocus()
                    4 -> state.edit { insert(0, "["); append("]"); selection = TextRange(5, 2) }
                    6 -> {
                        val key = java.awt.event.KeyEvent(java.awt.Canvas(), java.awt.event.KeyEvent.KEY_TYPED,
                            1000 + time / 1000, 0, java.awt.event.KeyEvent.VK_UNDEFINED, 'Q')
                        host.scene.sendKeyEvent(KeyEvent(Key.Unknown, KeyEventType.Unknown, codePoint = 'Q'.code, nativeEvent = key))
                    }
                    8 -> state.setTextAndSelectAll("two")
                    10 -> state.edit { delete(0, 2); revertAllChanges() }
                    12 -> state.clearText()
                    16 -> state = TextFieldState("a😀b", TextRange(3, 1))
                    20 -> state.edit { replace(1, 3, "ok") }
                }
                host.frame(time)
                if (frame !in listOf(0, 2, 4, 6, 8, 10, 12, 16, 20, 32)) continue
                writer.submit(host.snapshot("frame-$frame", "frame-$frame", listOf(ProbePoint("field", "editor", null, listOf(
                    text("text", state.text.toString(), "text", "editor.text"), number("start", state.selection.start.toDouble(), "utf16"),
                    number("end", state.selection.end.toDouble(), "utf16"), flag("focus", focused)
                )))))
            }
        }
    }
}
