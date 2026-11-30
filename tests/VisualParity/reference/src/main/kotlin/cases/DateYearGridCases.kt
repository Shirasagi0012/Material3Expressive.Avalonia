@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.PointerEventType
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.*
import androidx.compose.ui.unit.*
import java.time.LocalDate
import java.util.Locale
import kotlinx.serialization.Serializable

@Serializable data class DateYearGridConfig(val initialYear: Int = 2024, val rtl: Boolean = false, val wheel: Boolean = false)

@ParitySuite("date-year-grid")
class DateYearGridCases {
    @ParityScenario("years")
    suspend fun capture(writer: CaptureWriter) {
        val previous = Locale.getDefault()
        try {
            Locale.setDefault(Locale.US)
            captureYears(writer)
        } finally {
            Locale.setDefault(previous)
        }
    }

    private suspend fun captureYears(writer: CaptureWriter) {
        val c = writer.readConfig<DateYearGridConfig>()
        val state = DatePickerState(locale = Locale.US, initialDisplayedMonthMillis = LocalDate.of(c.initialYear, 2, 1).toEpochDay() * 86400000L,
            yearRange = 1900..2099)
        val probe = Probe()
        val density = ComposeHost.RenderScale.toFloat()
        ComposeHost(writer, 400, 560).use { host ->
            host.mount {
                val font = remember { CaseDefaults.font(writer) }
                MaterialTheme(colorScheme = lightColorScheme(), typography = Typography(fontFamily = font)) {
                    Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                        CompositionLocalProvider(LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                            DatePicker(state, probe.modifier().width(360.dp))
                        }
                    }
                }
            }
            host.frame(0)
            for (time in 16000L..512000L step 16000L) host.frame(time)
            val toggle = Offset(16f + (if (c.rtl) 300f else 60f), 164f)
            host.advanceTo(512000); host.input("down", toggle); host.frame(512000)
            host.advanceTo(528000); host.input("up", toggle); host.frame(528000)
            for (time in 544000L..1168000L step 16000L) host.frame(time)
            fun sample(id: String) {
                val years = mutableListOf<Triple<Int, LayoutCoordinates, Boolean>>()
                var viewport: LayoutCoordinates? = null
                fun read(node: Any, insideGrid: Boolean) {
                    val semantic = field(node, "_semanticsConfiguration") as SemanticsConfiguration?
                    val inGrid = insideGrid || semantic?.contains(SemanticsProperties.VerticalScrollAxisRange) == true
                    if (semantic != null && inGrid) {
                        val coordinates = node.javaClass.getMethod("getCoordinates").invoke(node) as LayoutCoordinates
                        if (semantic.contains(SemanticsProperties.VerticalScrollAxisRange)) viewport = coordinates
                        val year = semantic.getOrNull(SemanticsProperties.Text)?.firstOrNull()?.text?.takeIf { semantic.contains(SemanticsProperties.Selected) }
                            ?.let { Regex("[0-9]{4}").find(it)?.value?.toInt() }
                        if (year != null) years += Triple(year, coordinates, semantic.getOrNull(SemanticsProperties.Selected) == true)
                    }
                    val children = node.javaClass.methods.single { it.name.startsWith("getChildren$") && it.parameterCount == 0 }.invoke(node) as List<*>
                    children.forEach { read(checkNotNull(it), inGrid) }
                }
                read(checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode")), false)
                val grid = checkNotNull(viewport)
                val origin = grid.localToRoot(Offset.Zero)
                val points = years.mapNotNull { (year, coords, selected) ->
                    val pos = coords.localToRoot(Offset.Zero) - origin
                    if (pos.y >= grid.size.height || pos.y + coords.size.height <= 0) null
                    else ProbePoint("year-$year", "year", null, listOf(
                        number("x", (pos.x / density).toDouble(), "dip", definition = "year.x"),
                        number("y", (pos.y / density).toDouble(), "dip", definition = "year.y"),
                        flag("selected", selected, definition = "year.selected")))
                }.sortedBy { it.id }
                check(points.isNotEmpty()) { "No years in the viewport" }
                val bounds = ProbePoint("viewport", "year-viewport", null, listOf(
                    number("top", (origin.y / density).toDouble(), "dip", definition = "year-viewport.top"),
                    number("height", (grid.size.height / density).toDouble(), "dip", definition = "year-viewport.height")))
                writer.submit(host.snapshot(id, id, listOf(bounds) + points))
            }
            sample("opened")
            if (!c.wheel) return
            for (time in 1184000L..1664000L step 16000L) {
                host.advanceTo(time)
                if (time == 1184000L) {
                    host.scene.sendPointerEvent(PointerEventType.Scroll, Offset(192f, 300f) * density, scrollDelta = Offset(0f, 3f), timeMillis = 1000 + time / 1000)
                    host.scheduler.runCurrent(); writer.record(time, "input", "vertical wheel over years")
                }
                host.frame(time)
                if (time in listOf(1184000L, 1216000L, 1280000L, 1408000L, 1664000L)) sample("wheel-$time")
            }
        }
    }
}
