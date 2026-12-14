@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.unit.*
import java.util.Locale
import kotlinx.serialization.Serializable

@Serializable data class DateInputLayoutConfig(val range: Boolean, val rtl: Boolean = false, val header: Boolean = false)

@ParitySuite("date-input-layout")
class DateInputLayoutCases {
    @ParityScenario("layout")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<DateInputLayoutConfig>()
        val previous = Locale.getDefault()
        Locale.setDefault(Locale.US)
        try {
            val single = DatePickerState(locale = Locale.US, initialDisplayedMonthMillis = 1706745600000L, initialDisplayMode = DisplayMode.Input)
            val range = DateRangePickerState(locale = Locale.US, initialDisplayedMonthMillis = 1706745600000L, initialDisplayMode = DisplayMode.Input)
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
                                        showModeToggle = false, focusRequester = null)
                                }
                            }
                        }
                    }
                }
                host.frame(0)
                fun editors() = buildList<Pair<LayoutCoordinates, SemanticsConfiguration>> {
                    fun visit(node: Any) {
                        val semantics = cachedSemantics(node)
                        if (semantics?.contains(SemanticsProperties.EditableText) == true) {
                            add((node.javaClass.getMethod("getCoordinates").invoke(node) as LayoutCoordinates) to semantics)
                        } else layoutChildren(node).forEach(::visit)
                    }
                    visit(checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode")))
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
