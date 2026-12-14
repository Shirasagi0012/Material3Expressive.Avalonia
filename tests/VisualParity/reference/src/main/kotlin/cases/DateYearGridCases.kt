@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusDirection
import androidx.compose.ui.focus.FocusManager
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.*
import androidx.compose.ui.unit.*
import java.time.LocalDate
import java.util.Locale
import kotlinx.serialization.Serializable

@Serializable data class DateYearGridConfig(val initialYear: Int = 2024, val rtl: Boolean = false, val wheel: Boolean = false,
    val moveRows: Int = 0, val width: Int = 360, val disabledYears: List<Int>? = null, val trackMotion: Boolean = false)

@ParitySuite("date-year-grid")
class DateYearGridCases {
    @ParityScenario("years")
    suspend fun capture(writer: CaptureWriter) {
        withReferenceLocale(Locale.US) {
            captureYears(writer)
        }
    }

    private suspend fun captureYears(writer: CaptureWriter) {
        val c = writer.readConfig<DateYearGridConfig>()
        val selectable = c.disabledYears?.let { disabled ->
            object : SelectableDates {
                override fun isSelectableYear(year: Int) = year !in disabled
            }
        } ?: DatePickerDefaults.AllDates
        lateinit var focus: FocusManager
        val state = DatePickerState(locale = Locale.US, initialDisplayedMonthMillis = LocalDate.of(c.initialYear, 2, 1).toEpochDay() * 86400000L,
            yearRange = 1900..2099, selectableDates = selectable)
        val probe = Probe()
        val density = ComposeHost.RenderScale.toFloat()
        ComposeHost(writer, c.width + 40, 560).use { host ->
            host.mount {
                focus = LocalFocusManager.current
                val font = remember { CaseDefaults.font(writer) }
                MaterialTheme(colorScheme = lightColorScheme(), typography = Typography(fontFamily = font)) {
                    Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                        CompositionLocalProvider(LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                            DatePicker(state, probe.modifier().width(c.width.dp))
                        }
                    }
                }
            }
            host.frame(0)
            for (time in 16000L..512000L step 16000L) host.frame(time)
            val toggle = Offset(16f + (if (c.rtl) c.width - 60f else 60f), 164f)
            host.advanceTo(512000); host.input("down", toggle); host.frame(512000)
            host.advanceTo(528000); host.input("up", toggle); host.frame(528000)
            for (time in 544000L..1168000L step 16000L) host.frame(time)
            fun sample(id: String, image: Boolean = true) {
                val years = mutableListOf<Triple<Int, LayoutCoordinates, Boolean>>()
                var viewport: LayoutCoordinates? = null
                var focusedYear = -1
                fun read(node: Any, insideGrid: Boolean) {
                    val semantic = cachedSemantics(node)
                    val inGrid = insideGrid || semantic?.contains(SemanticsProperties.VerticalScrollAxisRange) == true
                    if (semantic != null && inGrid) {
                        val coordinates = node.javaClass.getMethod("getCoordinates").invoke(node) as LayoutCoordinates
                        if (semantic.contains(SemanticsProperties.VerticalScrollAxisRange)) viewport = coordinates
                        val year = semantic.getOrNull(SemanticsProperties.Text)?.firstOrNull()?.text?.takeIf { semantic.contains(SemanticsProperties.Selected) }
                            ?.let { Regex("[0-9]{4}").find(it)?.value?.toInt() }
                        if (year != null) {
                            years += Triple(year, coordinates, semantic.getOrNull(SemanticsProperties.Selected) == true)
                            if (semantic.getOrNull(SemanticsProperties.Focused) == true) focusedYear = year
                        }
                    }
                    layoutChildren(node).forEach { read(it, inGrid) }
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
                val keyboard = if (c.moveRows == 0) emptyList() else listOf(ProbePoint("focus", "year-grid-focus", null,
                    listOf(number("year", focusedYear.toDouble(), "year", definition = "date-picker.focused-year"))))
                writer.submit(host.snapshot(id, id, keyboard + bounds + points, image))
            }
            if (c.moveRows != 0) {
                val frames = FrameGrid(host)
                frames.skipElapsedFrames()
                val selected = semanticsUnder(probe.coordinates).single {
                    it.getOrNull(SemanticsProperties.Selected) == true &&
                        it.getOrNull(SemanticsProperties.Text)?.any { text -> text.text.contains(c.initialYear.toString()) } == true
                }
                check(selected.getOrNull(SemanticsActions.RequestFocus)?.action?.invoke() == true)
                writer.record(1168000, "input", "Focus selected year")
                host.draw(); frames.advanceTo(1232000); sample("opened")
                // Skiko does not map desktop arrow keys. Ask the real manager
                // to evaluate Compose's directional and beyond-bounds searches.
                val direction = if (c.moveRows < 0) FocusDirection.Up else FocusDirection.Down
                for (step in 1..kotlin.math.abs(c.moveRows)) {
                    val time = 1233000L + (step - 1) * 512000L
                    frames.advanceTo(time)
                    focus.moveFocus(direction)
                    writer.record(time, "input", "FocusManager.moveFocus($direction)")
                    host.scheduler.runCurrent(); host.draw()
                    if (c.trackMotion && step >= 5) {
                        for (frame in 1 until 32) {
                            frames.advanceTo(time - 1000 + frame * 16000)
                            sample("move-$step-$frame", image = false)
                        }
                    }
                    frames.advanceTo(time + 511000)
                    sample("row-$step")
                }
                return
            }
            sample("opened")
            if (!c.wheel) return
            for (time in 1184000L..1664000L step 16000L) {
                host.advanceTo(time)
                if (time == 1184000L) {
                    host.sendWheelPx(Offset(192f, 300f) * density, Offset(0f, 3f))
                    host.scheduler.runCurrent(); writer.record(time, "input", "vertical wheel over years")
                }
                host.frame(time)
                if (time in listOf(1184000L, 1216000L, 1280000L, 1408000L, 1664000L)) sample("wheel-$time")
            }
        }
    }
}
