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
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class SearchQueryConfig(val booleanExpanded: Boolean)

@ParitySuite("shared-search-query")
class SearchQueryCases {
    @ParityScenario("query")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<SearchQueryConfig>()
        var query by mutableStateOf(TextFieldState("abc", TextRange(2, 1)))
        val old = query
        var expanded by mutableStateOf(false)
        var submitted = ""
        val focus = FocusRequester()
        lateinit var search: SearchBarState
        ComposeHost(writer, 400, 160).use { host ->
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                    search = rememberSearchBarState()
                    Column(Modifier.fillMaxSize().background(Color.White), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        repeat(2) { index ->
                            val modifier = (if (index == 0) Modifier.focusRequester(focus) else Modifier).width(360.dp)
                            if (config.booleanExpanded) SearchBarDefaults.InputField(state = query, onSearch = { submitted = it },
                                expanded = expanded, onExpandedChange = { expanded = it }, modifier = modifier,
                                inputTransformation = InputTransformation.maxLength(3))
                            else SearchBarDefaults.InputField(textFieldState = query, searchBarState = search,
                                onSearch = { submitted = it }, modifier = modifier, inputTransformation = InputTransformation.maxLength(3))
                        }
                    }
                }
            }
            fun type(c: Char) {
                val native = java.awt.event.KeyEvent(java.awt.Canvas(), java.awt.event.KeyEvent.KEY_TYPED,
                    1000 + host.timeUs / 1000, 0, java.awt.event.KeyEvent.VK_UNDEFINED, c)
                host.scene.sendKeyEvent(KeyEvent(Key.Unknown, KeyEventType.Unknown, codePoint = c.code, nativeEvent = native))
            }
            for (frame in 0..55) {
                val time = frame * 16000L
                host.advanceTo(time)
                when (frame) {
                    2 -> focus.requestFocus()
                    4 -> query.edit { selection = TextRange(2, 1) }
                    6 -> type('x')
                    8 -> type('y')
                    10 -> query = TextFieldState("new-query", TextRange(7, 2))
                    12 -> old.setTextAndPlaceCursorAtEnd("old record")
                    14 -> query.setTextAndSelectAll("go")
                    16 -> type('q')
                    18 -> type('z')
                    50 -> { host.scene.sendKeyEvent(KeyEvent(Key.Enter, KeyEventType.KeyDown))
                        host.scene.sendKeyEvent(KeyEvent(Key.Enter, KeyEventType.KeyUp)) }
                }
                host.frame(time)
                if (frame !in listOf(0, 3, 4, 6, 8, 11, 12, 14, 16, 18, 24, 50, 55)) continue
                writer.submit(host.snapshot("frame-$frame", "frame-$frame", listOf(ProbePoint("search", "query", null, listOf(
                    text("query", query.text.toString(), "text", "search.query"), text("submitted", submitted, "text", "search.submitted"),
                    number("start", query.selection.start.toDouble(), "utf16"), number("end", query.selection.end.toDouble(), "utf16"),
                    flag("expanded", if (config.booleanExpanded) expanded else search.targetValue == SearchBarValue.Expanded)
                )))))
            }
        }
    }
}
