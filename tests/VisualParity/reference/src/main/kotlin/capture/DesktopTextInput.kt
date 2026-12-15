@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.ui.input.key.*
import java.awt.Canvas
import java.awt.event.KeyEvent as AwtKeyEvent

// Fixed desktop Foundation recognizes KEY_TYPED. Sending a code point as a
// generic key-down goes through navigation instead. The caller owns frame timing.
internal fun ComposeHost.typeCharacter(character: Char) {
    val native = AwtKeyEvent(Canvas(), AwtKeyEvent.KEY_TYPED, 1000 + timeUs / 1000,
        0, AwtKeyEvent.VK_UNDEFINED, character)
    scene.sendKeyEvent(KeyEvent(Key.Unknown, KeyEventType.Unknown, codePoint = character.code, nativeEvent = native))
}
