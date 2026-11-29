@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.focusable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.text.input.KeyboardActionHandler
import androidx.compose.foundation.text.input.TextFieldLineLimits
import androidx.compose.foundation.text.input.TextFieldState
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.focus.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.*
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class SecureActionConfig(val action: String, val handler: String, val outlined: Boolean = false,
    val secure: Boolean = true, val multiline: Boolean = false, val readOnly: Boolean = false)

@ParitySuite("secure-keyboard-action")
class SecureKeyboardActionCases {
    @ParityScenario("keyboard") suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<SecureActionConfig>()
        val action = when (c.action) {
            "Default" -> ImeAction.Default
            "Return" -> ImeAction.None
            "Go" -> ImeAction.Go
            "Send" -> ImeAction.Send
            "Search" -> ImeAction.Search
            "Done" -> ImeAction.Done
            "Next" -> ImeAction.Next
            "Previous" -> ImeAction.Previous
            else -> error(c.action)
        }
        val state = TextFieldState()
        val requester = FocusRequester()
        val options = KeyboardOptions(autoCorrectEnabled = false, keyboardType = if (c.secure) KeyboardType.Password else KeyboardType.Text, imeAction = action)
        var requests = 0
        var bubbled = 0
        var before = false
        var field = false
        var after = false
        val handler = if (c.handler == "none") null else KeyboardActionHandler { performDefaultAction ->
            requests++
            if (c.handler == "delegate") performDefaultAction()
        }
        ComposeHost(writer, 320, 160).use { host ->
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive(),
                    typography = Typography(fontFamily = CaseDefaults.font(writer))) {
                    Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.Center) {
                        Column(Modifier.width(280.dp).onKeyEvent {
                            if (it.key == Key.Enter && it.type == KeyEventType.KeyDown) bubbled++
                            false
                        }) {
                            Box(Modifier.fillMaxWidth().height(12.dp).onFocusChanged { before = it.isFocused }.focusable())
                            val modifier = Modifier.fillMaxWidth().focusRequester(requester).onFocusChanged { field = it.isFocused }
                            val limits = if (c.multiline) TextFieldLineLimits.MultiLine() else TextFieldLineLimits.SingleLine
                            if (!c.secure && c.outlined) OutlinedTextField(state, modifier, keyboardOptions = options,
                                onKeyboardAction = handler, lineLimits = limits, readOnly = c.readOnly,
                                colors = OutlinedTextFieldDefaults.colors(cursorColor = Color.Transparent))
                            else if (!c.secure) TextField(state, modifier, keyboardOptions = options,
                                onKeyboardAction = handler, lineLimits = limits, readOnly = c.readOnly,
                                colors = TextFieldDefaults.colors(cursorColor = Color.Transparent))
                            else if (c.outlined) OutlinedSecureTextField(state, modifier, keyboardOptions = options,
                                onKeyboardAction = handler, colors = OutlinedTextFieldDefaults.colors(cursorColor = Color.Transparent))
                            else SecureTextField(state, modifier, keyboardOptions = options, onKeyboardAction = handler,
                                colors = TextFieldDefaults.colors(cursorColor = Color.Transparent))
                            Box(Modifier.fillMaxWidth().height(12.dp).onFocusChanged { after = it.isFocused }.focusable())
                        }
                    }
                }
            }
            host.frame(0)
            requester.requestFocus()
            host.draw()
            host.frame(0)
            fun sample(id: String) = writer.submit(host.snapshot(id, id, listOf(ProbePoint("field", if (c.secure) "secure-field" else "text-field", null, listOf(
                number("action-count", requests.toDouble(), "count"), number("bubbled-down", bubbled.toDouble(), "count"),
                text("focus", when { before -> "before"; field -> "field"; after -> "after"; else -> "none" }, "text"),
                number("length", state.text.length.toDouble(), "utf16"))))))
            sample("focused")
            for ((time, type) in listOf(16000L to KeyEventType.KeyDown, 32000L to KeyEventType.KeyUp)) {
                host.advanceTo(time)
                host.scene.sendKeyEvent(KeyEvent(Key.Enter, type))
                host.scheduler.runCurrent()
                host.draw()
                host.frame(time)
                sample(if (type == KeyEventType.KeyDown) "key-down" else "key-up")
            }
            for (time in 48000L..800000L step 16000L) host.frame(time)
            sample("settled")
        }
    }
}


@ParitySuite("text-field-keyboard-action")
class TextFieldKeyboardActionCases {
    @ParityScenario("keyboard") suspend fun capture(writer: CaptureWriter) = SecureKeyboardActionCases().capture(writer)
}
