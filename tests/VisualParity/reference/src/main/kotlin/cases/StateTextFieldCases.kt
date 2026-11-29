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

@Serializable data class StateTextConfig(val outlined: Boolean, val filter: Boolean = false)

@ParitySuite("state-text-field")
class StateTextFieldCases {
    @ParityScenario("edit")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<StateTextConfig>()
        var state by mutableStateOf(TextFieldState("draft", TextRange(4, 1)))
        var filter: InputTransformation? by mutableStateOf(if (c.filter)
            InputTransformation.maxLength(4).byValue { original, proposed ->
                if ('!' in proposed) original else proposed.toString().uppercase()
            } else null)
        val requester = FocusRequester()
        var focused = false
        ComposeHost(writer, 360, 144).use { host ->
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                    Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.Center) {
                        val modifier = Modifier.width(280.dp).focusRequester(requester).onFocusChanged { focused = it.isFocused }
                        if (c.outlined) OutlinedTextField(state = state, inputTransformation = filter, modifier = modifier, lineLimits = TextFieldLineLimits.SingleLine)
                        else TextField(state = state, inputTransformation = filter, modifier = modifier, lineLimits = TextFieldLineLimits.SingleLine)
                    }
                }
            }
            fun type(character: Char) {
                val key = java.awt.event.KeyEvent(java.awt.Canvas(), java.awt.event.KeyEvent.KEY_TYPED,
                    1000 + host.timeUs / 1000, 0, java.awt.event.KeyEvent.VK_UNDEFINED, character)
                host.scene.sendKeyEvent(KeyEvent(Key.Unknown, KeyEventType.Unknown, codePoint = character.code, nativeEvent = key))
            }
            for (frame in 0..32) {
                val time = frame * 16000L
                host.advanceTo(time)
                if (c.filter) when (frame) {
                    2 -> requester.requestFocus()
                    4 -> state.setTextAndSelectAll("abcde")
                    6, 12, 16 -> type('k')
                    8, 20 -> type('!')
                    10 -> type('3')
                    18 -> type('f')
                    22 -> state.setTextAndSelectAll("raw-over-limit")
                    24 -> type('z')
                    26 -> filter = null
                    28 -> type('!')
                } else when (frame) {
                    2 -> requester.requestFocus()
                    4 -> state.edit { insert(0, "["); append("]"); selection = TextRange(5, 2) }
                    6 -> type('Q')
                    8 -> state.setTextAndSelectAll("two")
                    10 -> state.edit { delete(0, 2); revertAllChanges() }
                    12 -> state.clearText()
                    16 -> state = TextFieldState("a😀b", TextRange(3, 1))
                    20 -> state.edit { replace(1, 3, "ok") }
                }
                host.frame(time)
                if (frame !in listOf(0, 2, 4, 6, 8, 10, 12, 16, 20, 32) && !(c.filter && frame in listOf(18, 22, 24, 28))) continue
                writer.submit(host.snapshot("frame-$frame", "frame-$frame", listOf(ProbePoint("field", "editor", null, listOf(
                    text("text", state.text.toString(), "text", "editor.text"), number("start", state.selection.start.toDouble(), "utf16"),
                    number("end", state.selection.end.toDouble(), "utf16"), flag("focus", focused)
                )))))
            }
        }
    }
}
