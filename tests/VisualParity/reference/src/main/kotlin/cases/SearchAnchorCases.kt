@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.input.TextFieldState
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.*
import kotlinx.coroutines.awaitCancellation
import kotlinx.serialization.Serializable

@Serializable data class SearchAnchorConfig(val host: String, val dark: Boolean, val rtl: Boolean, val query: String,
    val affixes: Boolean = false, val enabled: Boolean = true, val width: Int = 480)

@ParitySuite("search-anchor")
class SearchAnchorCases {
    @ParityScenario("field") suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<SearchAnchorConfig>()
        var session = false
        val platform = object : PlatformContext by PlatformContext.Empty() {
            override suspend fun startInputMethod(request: PlatformTextInputMethodRequest): Nothing {
                session = true
                try { awaitCancellation() } finally { session = false }
            }
        }
        ComposeHost(writer, c.width, 160, platform).use { host ->
            val input = Probe()
            val requester = FocusRequester()
            val query = TextFieldState(c.query)
            var focused = false
            val slots = mutableMapOf<String, Pair<Color, Double>>()
            val slotBounds = mutableMapOf<String, Probe>()
            @Composable fun slot(name: String, value: String) {
                val color = LocalContentColor.current
                val fontSize = LocalTextStyle.current.fontSize.value.toDouble()
                SideEffect { slots[name] = color to fontSize }
                Text(value, modifier = slotBounds.getOrPut(name) { Probe() }.modifier())
            }
            host.mount {
                MaterialTheme(colorScheme = if (c.dark) darkColorScheme() else lightColorScheme(),
                    typography = Typography(fontFamily = CaseDefaults.font(writer))) {
                    val state = rememberSearchBarState()
                    val field: @Composable () -> Unit = {
                        SearchBarDefaults.InputField(textFieldState = query, searchBarState = state, onSearch = {}, enabled = c.enabled,
                            modifier = input.modifier().focusRequester(requester).onFocusChanged { focused = it.isFocused },
                            textStyle = if (c.affixes) LocalTextStyle.current.copy(fontSize = 30.sp, lineHeight = 36.sp) else LocalTextStyle.current,
                            prefix = if (c.affixes) ({ slot("prefix", "in:") }) else null,
                            suffix = if (c.affixes) ({ slot("suffix", "km") }) else null,
                            placeholder = { if (c.affixes) slot("placeholder", "Search") else Text("Search") })
                    }
                    CompositionLocalProvider(LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                        Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                            when (c.host) {
                                "collapsed" -> SearchBar(state = state, inputField = field)
                                "app-bar" -> AppBarWithSearch(state = state, inputField = field, windowInsets = WindowInsets(0))
                                else -> field()
                            }
                        }
                    }
                }
            }
            host.frame(-1000)
            host.frame(0)
            fun sample(id: String, image: Boolean) = writer.submit(host.snapshot(id, id, listOf(
                ProbePoint("input", "search-input", null, input.geometry(physicalCorners = true)),
                ProbePoint("platform", "text-input", "input", listOf(
                    flag("focused", focused, definition = "search-input.focused"),
                    flag("session", session, definition = "search-input.platform-session"),
                    text("query", query.text.toString(), "text", "search-input.query")))
            ) + slots.map { (name, style) ->
                val argb = style.first.toArgb()
                ProbePoint(name, "decoration", "input", slotBounds.getValue(name).geometry(physicalCorners = true) + listOf(
                    vector("color", "color", listOf(16, 8, 0, 24).map { ((argb ushr it) and 255).toDouble() },
                        "srgba8", "none", "properties", "search-input.slot-color"),
                    number("fontSize", style.second, "sp", definition = "search-input.slot-font-size")))
            }, image = image))
            sample("initial", true)
            if (!c.enabled) return
            requester.requestFocus()
            host.draw()
            host.frame(16000)
            sample("focused", false)
        }
    }
}
