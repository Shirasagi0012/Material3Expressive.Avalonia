@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.semantics.*
import androidx.compose.ui.unit.dp
import java.util.Locale
import kotlinx.serialization.Serializable

@Serializable data class DateHeaderVariantConfig(val range: Boolean, val slots: String)

@ParitySuite("date-header-variant")
class DateHeaderVariantCases {
    @ParityScenario("header")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<DateHeaderVariantConfig>()
        val old = Locale.getDefault()
        Locale.setDefault(Locale.US)
        try {
            val single = DatePickerState(locale = Locale.US, initialDisplayedMonthMillis = 1706745600000L)
            val range = DateRangePickerState(locale = Locale.US, initialDisplayedMonthMillis = 1706745600000L)
            val probe = Probe()
            ComposeHost(writer, 400, 600).use { host ->
                host.mount {
                    MaterialTheme(colorScheme = lightColorScheme()) {
                        Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                            val m = probe.modifier().width(360.dp)
                            if (c.range) {
                                val size = m.height(560.dp)
                                when (c.slots) {
                                    "full" -> DateRangePicker(range, size)
                                    "title" -> DateRangePicker(range, size, headline = null, showModeToggle = false)
                                    "headline" -> DateRangePicker(range, size, title = null, showModeToggle = false)
                                    else -> DateRangePicker(range, size, title = null, headline = null, showModeToggle = c.slots == "toggle")
                                }
                            } else when (c.slots) {
                                "full" -> DatePicker(single, m)
                                "title" -> DatePicker(single, m, headline = null, showModeToggle = false)
                                "headline" -> DatePicker(single, m, title = null, showModeToggle = false)
                                else -> DatePicker(single, m, title = null, headline = null, showModeToggle = c.slots == "toggle")
                            }
                        }
                    }
                }
                host.frame(0)
                for (t in 16000L..512000L step 16000L) host.frame(t)
                fun children(layout: Any) = (layout.javaClass.methods.single { it.name.startsWith("getChildren$") && it.parameterCount == 0 }
                    .invoke(layout) as List<*>).filterNotNull()
                fun coordinates(node: Any) = node.javaClass.getMethod("getCoordinates").invoke(node) as LayoutCoordinates
                val root = checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode"))
                // First direct child of DateEntryContainer's Column is the real DatePickerHeader.
                val header = children(root).first()
                fun sample(id: String) {
                    val extent = coordinates(header).size.height.toDouble() / ComposeHost.RenderScale
                    val mode = if (c.range) range.displayMode else single.displayMode
                    writer.submit(host.snapshot(id, id, listOf(ProbePoint("header", "date-header", null, listOf(
                        number("height", extent, "dip", definition = "date-header.extent"),
                        flag("input", mode == DisplayMode.Input, definition = "date-header.input"))))))
                }
                sample("calendar")
                if (c.slots != "toggle") return
                fun findToggle(node: Any): LayoutCoordinates? {
                    val semantics = field(node, "_semanticsConfiguration") as SemanticsConfiguration?
                    if (semantics?.getOrNull(SemanticsProperties.ContentDescription)?.any { it.contains("input mode", ignoreCase = true) || it.contains("text input", ignoreCase = true) } == true)
                        return coordinates(node)
                    return children(node).firstNotNullOfOrNull(::findToggle)
                }
                val target = checkNotNull(findToggle(header))
                val center = target.localToRoot(Offset(target.size.width / 2f, target.size.height / 2f)) / ComposeHost.RenderScale.toFloat()
                host.advanceTo(528000); host.input("down", center); host.frame(528000)
                host.advanceTo(544000); host.input("up", center); host.frame(544000)
                for (t in 560000L..1200000L step 16000L) host.frame(t)
                sample("input")
            }
        } finally { Locale.setDefault(old) }
    }
}
