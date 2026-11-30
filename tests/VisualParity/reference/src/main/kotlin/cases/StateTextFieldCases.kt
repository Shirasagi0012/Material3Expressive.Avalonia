@file:OptIn(androidx.compose.foundation.ExperimentalFoundationApi::class, androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.ui.ExperimentalComposeUiApi::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class)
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
import androidx.compose.ui.platform.PlatformContext
import androidx.compose.ui.platform.PlatformTextInputMethodRequest
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class StateTextConfig(val outlined: Boolean, val filter: Boolean = false, val changes: Boolean = false, val ime: Boolean = false)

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
        var ranges = ""
        fun record(buffer: TextFieldBuffer) {
            ranges = (0 until buffer.changes.changeCount).joinToString("|") { i ->
                val original = buffer.changes.getOriginalRange(i)
                val current = buffer.changes.getRange(i)
                "${original.start},${original.end}>${current.start},${current.end}"
            }
        }
        if (c.changes) filter = InputTransformation { record(this) }
        var proposals = 0
        if (c.ime) filter = InputTransformation {
            proposals++
            if (selection == TextRange(0, length)) revertAllChanges()
        }
        var inputRequest: PlatformTextInputMethodRequest? = null
        val platform = if (!c.ime) PlatformContext.Empty() else object : PlatformContext by PlatformContext.Empty() {
            override suspend fun startInputMethod(request: PlatformTextInputMethodRequest): Nothing {
                inputRequest = request
                try { kotlinx.coroutines.awaitCancellation() } finally { if (inputRequest === request) inputRequest = null }
            }
        }
        val requester = FocusRequester()
        var focused = false
        ComposeHost(writer, 360, 144, platform).use { host ->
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
                if (c.ime) when (frame) {
                    2 -> requester.requestFocus()
                    4 -> checkNotNull(inputRequest).editText { setSelection(1, 3) }
                    6 -> checkNotNull(inputRequest).editText { setSelection(0, 5) }
                    8 -> checkNotNull(inputRequest).editText { setSelection(3, 1) }
                } else if (c.changes) when (frame) {
                    2 -> requester.requestFocus()
                    4 -> state.setTextAndPlaceCursorAtEnd("abcdefghij")
                    6 -> state.edit { replace(1, 3, "X"); delete(6, 8); record(this) }
                    8 -> state.edit { insert(0, "!"); insert(length, "?"); replace(2, length - 1, "xy"); record(this) }
                    10 -> state.edit { delete(0, length); revertAllChanges(); record(this) }
                    12 -> { state.setTextAndSelectAll("aaaa"); state.edit { selection = TextRange(1, 2) } }
                    16 -> type('a')
                    20 -> { host.scene.sendKeyEvent(KeyEvent(Key.Backspace, KeyEventType.KeyDown))
                        host.scene.sendKeyEvent(KeyEvent(Key.Backspace, KeyEventType.KeyUp)) }
                } else if (c.filter) when (frame) {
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
                val fields = mutableListOf(
                    text("text", state.text.toString(), "text", "editor.text"), number("start", state.selection.start.toDouble(), "utf16"),
                    number("end", state.selection.end.toDouble(), "utf16"), flag("focus", focused)
                )
                if (c.changes) fields.add(text("ranges", ranges, "text", "editor.changes"))
                if (c.ime) fields.add(number("proposals", proposals.toDouble(), "count"))
                writer.submit(host.snapshot("frame-$frame", "frame-$frame", listOf(ProbePoint("field", "editor", null, fields))))
            }
        }
    }
}
