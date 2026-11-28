@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.*
import androidx.compose.ui.graphics.colorspace.ColorSpaces
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.unit.dp
import java.time.LocalDate
import java.util.Locale
import kotlin.math.roundToInt
import kotlinx.serialization.Serializable

@Serializable data class DateCellColorConfig(val kind: String)

@ParitySuite("date-cell-color")
class DateCellColorCases {
    @ParityScenario("colors")
    suspend fun capture(writer: CaptureWriter) {
        val kind = writer.readConfig<DateCellColorConfig>().kind
        val previousLocale = Locale.getDefault()
        Locale.setDefault(Locale.US)
        try {
            val first = LocalDate.of(2024, 2, 10)
            fun millis(date: LocalDate) = date.toEpochDay() * 86400000
            val single = DatePickerState(locale = Locale.US, initialDisplayedMonthMillis = millis(first), yearRange = 2020..2029)
            val range = DateRangePickerState(locale = Locale.US, initialDisplayedMonthMillis = millis(first), yearRange = 2024..2024,
                selectableDates = object : SelectableDates { override fun isSelectableDate(utcTimeMillis: Long) = utcTimeMillis != millis(first) })
            val probe = Probe()
            ComposeHost(writer, 400, 600).use { host ->
                host.mount {
                    MaterialTheme(colorScheme = lightColorScheme()) {
                        Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                            if (kind == "range") DateRangePicker(range, probe.modifier().size(360.dp, 560.dp))
                            else DatePicker(single, probe.modifier().width(360.dp))
                        }
                    }
                }
                host.frame(0)
                for (t in 16000L..1200000L step 16000L) {
                    host.advanceTo(t)
                    if (kind == "year" && t == 464000L) host.input("down", Offset(76f, 164f))
                    if (kind == "year" && t == 480000L) host.input("up", Offset(76f, 164f))
                    host.frame(t)
                }
                fun children(layout: Any) = (layout.javaClass.methods.single { it.name.startsWith("getChildren$") && it.parameterCount == 0 }
                    .invoke(layout) as List<*>).filterNotNull()
                fun nodes(layout: Any): List<Any> {
                    val head = checkNotNull(field(checkNotNull(field(layout, "nodes")), "head"))
                    return generateSequence(head) { field(it, "child") }.toList() + children(layout).flatMap(::nodes)
                }
                fun rgba(name: String, color: Color): Measurement {
                    val srgb = color.convert(ColorSpaces.Srgb)
                    return vector(name, "color", listOf(srgb.red, srgb.green, srgb.blue, srgb.alpha).map { (it * 255).roundToInt().toDouble() },
                        "rgba8", "none", "properties", definition = "date-cell.$name")
                }
                fun sample(id: String) {
                    val points = mutableListOf<ProbePoint>()
                    fun visit(layout: Any) {
                        val semantics = field(layout, "_semanticsConfiguration") as SemanticsConfiguration?
                        val text = semantics?.getOrNull(SemanticsProperties.Text)?.firstOrNull()?.text.orEmpty()
                        val index = if (kind == "year" && text.startsWith("Navigate to year")) listOf("2024", "2025").indexOfFirst { text.contains(it) }
                            else if (kind != "year" && text.contains("February") && text.contains("2024")) (10..12).indexOfFirst { text.contains("February $it") }
                            else -1
                        if (index >= 0 && semantics?.contains(SemanticsProperties.Selected) == true) {
                            val modifiers = nodes(layout)
                            val textNode = modifiers.single { it.javaClass.simpleName in listOf("TextAnnotatedStringNode", "TextStringSimpleNode") }
                            val style = field(textNode, "style") as TextStyle
                            val override = (field(textNode, "overrideColor") as ColorProducer?)?.invoke() ?: Color.Unspecified
                            val background = modifiers.first { it.javaClass.simpleName == "BackgroundNode" }
                            val fill = Color((field(background, "color") as Long).toULong())
                            points += ProbePoint("cell-$index", "date-cell", null, listOf(rgba("label", if (override.isSpecified) override else style.color), rgba("container", fill)))
                        } else children(layout).forEach(::visit)
                    }
                    visit(checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode")))
                    check(points.size == if (kind == "year") 2 else 3) { "Incomplete $kind cells: $points" }
                    writer.submit(host.snapshot(id, id, points.sortedBy { it.id }))
                }
                sample("initial")
                for (t in 1216000L..1936000L step 16000L) {
                    host.advanceTo(t)
                    if (t == 1216000L || t == 1296000L) {
                        val reverse = t == 1296000L
                        when (kind) {
                            "year" -> single.displayedMonthMillis = millis(first.plusYears(if (reverse) 0 else 1))
                            "range" -> range.setSelection(millis(first), if (reverse) null else millis(first.plusDays(2)))
                            else -> single.selectedDateMillis = millis(if (reverse) first.plusDays(2) else first)
                        }
                        writer.record(t, "input", if (reverse) "retarget" else "select")
                    }
                    host.frame(t)
                    if (t in listOf(1216000L, 1232000L, 1264000L, 1296000L, 1328000L, 1408000L, 1936000L)) sample("frame-$t")
                }
            }
        } finally { Locale.setDefault(previousLocale) }
    }
}
