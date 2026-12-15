@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.ui.ExperimentalComposeUiApi::class)
package parity

import androidx.compose.foundation.text.input.*
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.key.*
import androidx.compose.ui.text.TextRange

internal fun captureClusterNavigation(host: ComposeHost, state: TextFieldState, requester: FocusRequester,
    prefix: Boolean, sample: (String, Long) -> Unit
) {
    state.setTextAndPlaceCursorAtEnd("office")
    host.frame(0)
    host.advanceTo(16000)
    requester.requestFocus()
    host.frame(16000)
    host.advanceTo(32000)
    state.edit { selection = TextRange(1) }
    sample("before", 32000)
    fun press(id: String, time: Long, key: Key) {
        host.advanceTo(time)
        host.scene.sendKeyEvent(KeyEvent(key, KeyEventType.KeyDown))
        host.scene.sendKeyEvent(KeyEvent(key, KeyEventType.KeyUp))
        sample(id, time)
    }
    press("right-1", 48000, Key.DirectionRight)
    press("right-2", 64000, Key.DirectionRight)
    press("left", 80000, Key.DirectionLeft)
    host.advanceTo(96000)
    val point = Offset(if (prefix) 80f else 71f, 72f)
    host.input("move", point)
    host.input("down", point)
    host.input("up", point)
    sample("pointer", 96000)
    press("delete", 112000, Key.Delete)
    host.advanceTo(128000)
    state.edit { replace(0, length, "office"); selection = TextRange(3) }
    sample("direct", 128000)
    press("backspace", 144000, Key.Backspace)
}
