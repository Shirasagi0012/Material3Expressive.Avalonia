@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.*
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.unit.*
import java.util.Locale
import kotlinx.serialization.Serializable

@Serializable data class DateInputLayoutConfig(val range: Boolean, val rtl: Boolean = false, val header: Boolean = false,
    val edits: List<String>? = null, val culture: String = "en-US")

@ParitySuite("date-input-layout")
class DateInputLayoutCases {
    @ParityScenario("layout")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<DateInputLayoutConfig>()
        val previous = Locale.getDefault()
        val locale = Locale.forLanguageTag(c.culture)
        Locale.setDefault(locale)
        try {
            val single = DatePickerState(locale = locale, initialDisplayedMonthMillis = 1706745600000L, initialDisplayMode = DisplayMode.Input)
            val range = DateRangePickerState(locale = locale, initialDisplayedMonthMillis = 1706745600000L, initialDisplayMode = DisplayMode.Input)
            val probe = Probe()
            var width by mutableStateOf(400.dp)
            ComposeHost(writer, 432, 340).use { host ->
                host.mount {
                    val type = Typography(fontFamily = remember { CaseDefaults.font(writer) })
                    MaterialTheme(colorScheme = lightColorScheme(), typography = type) {
                        Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                            CompositionLocalProvider(LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                                val modifier = probe.modifier().width(width)
                                when {
                                    c.header -> DateRangePicker(range, modifier, focusRequester = null)
                                    c.range -> DateRangePicker(range, modifier, title = null, headline = null,
                                        showModeToggle = false, focusRequester = null)
                                    else -> DatePicker(single, modifier, title = null, headline = null,
                                        showModeToggle = false, focusRequester = if (c.edits != null) remember { FocusRequester() } else null)
                                }
                            }
                        }
                    }
                }
                host.frame(0)
                fun locate(match: (SemanticsConfiguration) -> Boolean) = buildList<Pair<LayoutCoordinates, SemanticsConfiguration>> {
                    fun visit(node: Any) {
                        val semantics = cachedSemantics(node)
                        if (semantics != null && match(semantics)) {
                            add((node.javaClass.getMethod("getCoordinates").invoke(node) as LayoutCoordinates) to semantics)
                        } else layoutChildren(node).forEach(::visit)
                    }
                    visit(checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode")))
                }
                fun editors() = locate { it.contains(SemanticsProperties.EditableText) }
                if (c.edits != null) {
                    for (frame in 1..40) host.frame(frame * 16000L)
                    c.edits.forEachIndexed { i, edit ->
                        val time = (41 + i) * 16000L
                        host.advanceTo(time)
                        if (edit.length == 1) host.typeCharacter(edit.single())
                        else {
                            val key = when (edit) {
                                "left" -> Key.DirectionLeft
                                "right" -> Key.DirectionRight
                                "backspace" -> Key.Backspace
                                "delete" -> Key.Delete
                                else -> error(edit)
                            }
                            host.scene.sendKeyEvent(KeyEvent(key, KeyEventType.KeyDown))
                            host.scene.sendKeyEvent(KeyEvent(key, KeyEventType.KeyUp))
                        }
                        host.frame(time)
                        val semantics = editors().single().second
                        val selection = semantics[SemanticsProperties.TextSelectionRange]
                        val date = single.selectedDateMillis?.let { java.time.LocalDate.ofEpochDay(it / 86400000).toString() }.orEmpty()
                        val point = ProbePoint("editor", "date-input", null, listOf(
                            text("display", semantics[SemanticsProperties.EditableText].text),
                            text("message", semantics.getOrNull(SemanticsProperties.Error).orEmpty()),
                            text("date", date),
                            number("start", selection.start.toDouble(), "utf16"),
                            number("end", selection.end.toDouble(), "utf16"),
                            flag("focus", semantics[SemanticsProperties.Focused]),
                            flag("error", semantics.contains(SemanticsProperties.Error))))
                        val points = mutableListOf(point)
                        semantics.getOrNull(SemanticsProperties.Error)?.let { error ->
                            val (node, _) = locate {
                                it.getOrNull(SemanticsProperties.Text)?.singleOrNull()?.text == error
                            }.single()
                            points.add(ProbePoint("support", "text", null, probe.geometry(node)))
                        }
                        writer.submit(host.snapshot("edit-$i-$edit", edit, points))
                    }
                    return
                }
                fun setText(digits: String) {
                    check(editors().first().second[SemanticsActions.SetText].action?.invoke(AnnotatedString(digits)) == true)
                }
                fun box(node: LayoutCoordinates) = probe.geometry(node).filter { it.name == "box" || it.name == "size" }
                val samples = listOf("empty", "filled", "narrow", "invalid", "leap", "odd")
                for (frame in 1..samples.size * 20) {
                    val time = frame * 16000L
                    host.advanceTo(time)
                    when (frame) {
                        21 -> setText("02102024")
                        41 -> width = 320.dp
                        61 -> setText("02292023")
                        81 -> setText("02292024")
                        101 -> width = 359.75.dp
                    }
                    host.frame(time)
                    if (frame % 20 != 0) continue
                    val id = samples[frame / 20 - 1]
                    val points = mutableListOf(ProbePoint("picker", "date-picker", null, box(checkNotNull(probe.coordinates))))
                    editors().forEachIndexed { i, (node, semantics) ->
                        points.add(ProbePoint("input$i", "date-input", null, box(node) + listOf(
                            text("label", semanticsUnder(node).flatMap {
                                it.getOrNull(SemanticsProperties.ContentDescription).orEmpty()
                            }.single()),
                            text("digits", semantics[SemanticsProperties.EditableText].text.filter { it.isDigit() }),
                            flag("error", semantics.contains(SemanticsProperties.Error)))))
                    }
                    writer.submit(host.snapshot(id, id, points))
                }
            }
        } finally { Locale.setDefault(previous) }
    }
}
