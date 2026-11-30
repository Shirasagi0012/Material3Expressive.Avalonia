@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.*
import androidx.compose.ui.semantics.*
import androidx.compose.ui.unit.dp
import java.util.Locale
import kotlinx.serialization.Serializable

@Serializable data class DateInputFocusConfig(val range: Boolean, val automatic: Boolean = true, val reattach: Boolean = false, val culture: String = "en-US")

@ParitySuite("date-input-focus")
class DateInputFocusCases {
    @ParityScenario("focus")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<DateInputFocusConfig>()
        val old = Locale.getDefault()
        val locale = Locale.forLanguageTag(c.culture)
        Locale.setDefault(locale)
        try {
            val single = DatePickerState(locale = locale, initialDisplayedMonthMillis = 1706745600000L, initialDisplayMode = DisplayMode.Input)
            val range = DateRangePickerState(locale = locale, initialDisplayedMonthMillis = 1706745600000L, initialDisplayMode = DisplayMode.Input)
            val probe = Probe()
            var attached by mutableStateOf(true)
            var bubbled = 0
            ComposeHost(writer, 400, 360).use { host ->
                host.mount {
                    MaterialTheme(colorScheme = lightColorScheme()) {
                        Box(Modifier.fillMaxSize().background(Color.White).onKeyEvent {
                            if (it.type == KeyEventType.KeyDown && it.key == Key.Enter) bubbled++
                            false
                        }, contentAlignment = Alignment.TopCenter) {
                            if (attached) {
                                val requester = if (c.automatic) remember { FocusRequester() } else null
                                if (c.range) DateRangePicker(range, probe.modifier().width(360.dp), focusRequester = requester)
                                else DatePicker(single, probe.modifier().width(360.dp), focusRequester = requester)
                            }
                        }
                    }
                }
                host.frame(0)
                fun fields(): List<SemanticsConfiguration> {
                    fun read(layout: Any): List<SemanticsConfiguration> {
                        val own = field(layout, "_semanticsConfiguration") as SemanticsConfiguration?
                        if (own?.contains(SemanticsProperties.EditableText) == true) return listOf(own)
                        val children = layout.javaClass.methods.single { it.name.startsWith("getChildren$") && it.parameterCount == 0 }.invoke(layout) as List<*>
                        return children.flatMap { read(checkNotNull(it)) }
                    }
                    return if (attached) read(checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode"))) else emptyList()
                }
                for (t in listOf(1000L,100000L,180000L,299000L,301000L,340000L,360000L,479000L,481000L,600000L)) {
                    host.advanceTo(t)
                    if (c.reattach && t == 100000L) { attached = false; writer.record(t, "mutation", "detach") }
                    if (c.reattach && t == 180000L) { attached = true; writer.record(t, "mutation", "reattach") }
                    if (!c.automatic && t == 360000L) {
                        check(fields().first()[SemanticsActions.RequestFocus].action?.invoke() == true)
                        writer.record(t, "input", "focus first input")
                    }
                    host.frame(t)
                    val nodes = fields()
                    writer.submit(host.snapshot("frame-$t", "input", listOf(ProbePoint("fields", "date-input", null, listOf(
                        number("count", nodes.size.toDouble(), "count", definition = "date-input.fields"),
                        number("focus", nodes.indexOfFirst { it.getOrNull(SemanticsProperties.Focused) == true }.toDouble(), "index", definition = "date-input.focused-field")))),
                        image = t in listOf(299000L,340000L,600000L)))
                }
                for (i in fields().indices) {
                    val t = 616000L + i * 16000L
                    host.advanceTo(t)
                    check(fields()[i][SemanticsActions.RequestFocus].action?.invoke() == true)
                    host.scene.sendKeyEvent(KeyEvent(Key.Enter, KeyEventType.KeyDown))
                    host.scene.sendKeyEvent(KeyEvent(Key.Enter, KeyEventType.KeyUp))
                    host.scheduler.runCurrent(); host.frame(t)
                    val nodes = fields()
                    writer.submit(host.snapshot("submit-$i", "input", listOf(ProbePoint("fields", "date-input", null, listOf(
                        text("action", nodes[i][SemanticsProperties.ImeAction].toString()),
                        number("bubbled", bubbled.toDouble(), "count"),
                        number("focus", nodes.indexOfFirst { it.getOrNull(SemanticsProperties.Focused) == true }.toDouble(), "index")
                    ))), image = false))
                }
                if (c.culture == "ar-EG") for (i in fields().indices) {
                    val t = 660000L + 16000L * i
                    host.advanceTo(t)
                    val digits = if (i == 0) "١٠٠٢٢٠٢٤" else "٢٠٠٢٢٠٢٤"
                    check(fields()[i][SemanticsActions.SetText].action?.invoke(androidx.compose.ui.text.AnnotatedString(digits)) == true)
                    host.frame(t)
                    val millis = if (!c.range) single.selectedDateMillis else if (i == 0) range.selectedStartDateMillis else range.selectedEndDateMillis
                    val date = millis?.let { java.time.Instant.ofEpochMilli(it).atOffset(java.time.ZoneOffset.UTC).toLocalDate().toString() } ?: ""
                    writer.submit(host.snapshot("digits-$i", "input", listOf(ProbePoint("fields", "date-input", null, listOf(
                        text("selection", date), text("editable-digits", fields()[i][SemanticsProperties.EditableText].text.filter { it.isDigit() })
                    ))), image = false))
                }
            }
        } finally { Locale.setDefault(old) }
    }
}
