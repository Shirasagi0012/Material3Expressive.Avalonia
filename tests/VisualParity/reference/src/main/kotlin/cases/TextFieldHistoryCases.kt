@file:OptIn(androidx.compose.foundation.ExperimentalFoundationApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.input.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.SaverScope
import androidx.compose.ui.*
import androidx.compose.ui.focus.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.*
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class TextHistoryConfig(val outlined: Boolean, val restore: Boolean = false)

@ParitySuite("text-field-history")
class TextFieldHistoryCases {
    @ParityScenario("history")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<TextHistoryConfig>()
        var state by mutableStateOf(TextFieldState("P"))
        var history = state.undoState
        val focus = FocusRequester()
        ComposeHost(writer, 360, 144).use { host ->
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                    Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.Center) {
                        val modifier = Modifier.width(280.dp).focusRequester(focus)
                        if (c.outlined) OutlinedTextField(state = state, modifier = modifier, lineLimits = TextFieldLineLimits.SingleLine)
                        else TextField(state = state, modifier = modifier, lineLimits = TextFieldLineLimits.SingleLine)
                    }
                }
            }
            fun type(char: Char) {
                val key = java.awt.event.KeyEvent(java.awt.Canvas(), java.awt.event.KeyEvent.KEY_TYPED,
                    1000 + host.timeUs / 1000, 0, java.awt.event.KeyEvent.VK_UNDEFINED, char)
                host.scene.sendKeyEvent(KeyEvent(Key.Unknown, KeyEventType.Unknown, codePoint = char.code, nativeEvent = key))
            }
            val saverScope = object : SaverScope { override fun canBeSaved(value: Any) = true }
            fun recreate() {
                val saved = with(TextFieldState.Saver) { checkNotNull(saverScope.save(state)) }
                state = checkNotNull(TextFieldState.Saver.restore(saved))
                history = state.undoState
            }
            for (frame in 0..34) {
                val time = frame * 16000L
                host.advanceTo(time)
                if (c.restore) when (frame) {
                    2 -> focus.requestFocus()
                    4, 6, 10, 20 -> type('a')
                    8, 18, 24, 32 -> recreate()
                    12, 22, 28, 34 -> history.undo()
                    14, 26 -> history.redo()
                    16 -> state.edit { append("!"); placeCursorAtEnd() }
                    30 -> state.setTextAndSelectAll("branch")
                } else when (frame) {
                    2 -> focus.requestFocus()
                    4 -> type('a')
                    6 -> type('b')
                    8 -> history.undo()
                    10 -> history.redo()
                    12 -> state.edit { insert(0, "["); append("]"); selection = TextRange(4, 1) }
                    14 -> type('x')
                    16, 18 -> history.undo()
                    20 -> history.redo()
                    22 -> state.setTextAndPlaceCursorAtEnd("aaa")
                    24, 26 -> {
                        host.scene.sendKeyEvent(KeyEvent(Key.Backspace, KeyEventType.KeyDown))
                        host.scene.sendKeyEvent(KeyEvent(Key.Backspace, KeyEventType.KeyUp))
                    }
                    28 -> history.undo()
                    30 -> history.clearHistory()
                    32 -> history.redo()
                }
                host.frame(time)
                if (frame % 2 != 0) continue
                writer.submit(host.snapshot("frame-$frame", "frame-$frame", listOf(ProbePoint("history", "editor", null, listOf(
                    text("text", state.text.toString(), "text", "editor.text"), number("start", state.selection.start.toDouble(), "utf16"),
                    number("end", state.selection.end.toDouble(), "utf16"), flag("can-undo", history.canUndo), flag("can-redo", history.canRedo)
                )))))
            }
        }
    }
}
