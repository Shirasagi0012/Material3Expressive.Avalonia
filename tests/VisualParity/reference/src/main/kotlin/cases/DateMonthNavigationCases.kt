@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.*
import androidx.compose.ui.unit.*
import java.util.Locale
import kotlinx.serialization.Serializable

@Serializable data class DateMonthNavigationConfig(val rtl: Boolean, val width: Int = 360, val roboto: Boolean = false)

@ParitySuite("date-month-navigation")
class DateMonthNavigationCases {
    @ParityScenario("menu")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<DateMonthNavigationConfig>()
        val rtl = config.rtl
        val previousLocale = Locale.getDefault()
        Locale.setDefault(Locale.US)
        try {
            val state = DatePickerState(locale = Locale.US, initialDisplayedMonthMillis = 1706745600000L, yearRange = 2020..2029)
            val probe = Probe()
            ComposeHost(writer, config.width + 40, 560).use { host ->
                host.mount {
                    val typography = if (config.roboto) Typography(fontFamily = androidx.compose.runtime.remember { CaseDefaults.font(writer) })
                        else MaterialTheme.typography
                    MaterialTheme(colorScheme = lightColorScheme(), typography = typography) {
                        Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                            CompositionLocalProvider(LocalLayoutDirection provides if (rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                                DatePicker(state, probe.modifier().width(config.width.dp))
                            }
                        }
                    }
                }
                host.frame(0)
                fun descriptions(): Map<String, LayoutCoordinates> {
                    val result = mutableMapOf<String, LayoutCoordinates>()
                    fun read(layout: Any) {
                        val semantics = field(layout, "_semanticsConfiguration") as SemanticsConfiguration?
                        semantics?.getOrNull(SemanticsProperties.ContentDescription)?.forEach {
                            result[it] = layout.javaClass.getMethod("getCoordinates").invoke(layout) as LayoutCoordinates
                        }
                        semantics?.getOrNull(SemanticsProperties.Text)?.forEach {
                            if (it.text.contains("February ") && it.text.endsWith(", 2024"))
                                result[it.text] = layout.javaClass.getMethod("getCoordinates").invoke(layout) as LayoutCoordinates
                        }
                        val kids = layout.javaClass.methods.single { it.name.startsWith("getChildren$") && it.parameterCount == 0 }.invoke(layout) as List<*>
                        kids.forEach { read(checkNotNull(it)) }
                    }
                    read(checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode")))
                    return result
                }
                fun center(coordinates: LayoutCoordinates) = coordinates.localToRoot(Offset(coordinates.size.width / 2f, coordinates.size.height / 2f)) / ComposeHost.RenderScale.toFloat()
                fun isMenu(text: String) = text == "Switch to selecting a year" || text.startsWith("Swipe to select a year")
                for (t in 16000L..2240000L step 16000L) {
                    host.advanceTo(t)
                    if (t == 528000L) host.input("move", center(descriptions().getValue("Change to next month")))
                    if (t == 896000L) host.input("move", Offset(config.width + 38f, 555f))
                    if (t in listOf(1088000L, 1104000L, 1760000L, 1776000L))
                        host.input(if (t == 1088000L || t == 1760000L) "down" else "up", center(descriptions().entries.single { isMenu(it.key) }.value))
                    host.frame(t)
                    if (t in listOf(512000L, 592000L, 848000L, 1056000L, 1664000L, 2240000L)) {
                        val layout = descriptions()
                        val names = layout.keys
                        val geometry = if (t == 512000L) {
                            fun metric(key: String, value: Float) = number(key, value.toDouble(), "dip", definition = "date.month-menu.$key")
                            val label = layout.getValue("February 2024")
                            listOf(metric("month-width", label.size.width / ComposeHost.RenderScale.toFloat()),
                                metric("month-height", label.size.height / ComposeHost.RenderScale.toFloat()),
                                metric("month-x", center(label).x), metric("month-y", center(label).y),
                                metric("arrow-x", center(layout.getValue(names.single(::isMenu))).x),
                                metric("next-y", center(layout.getValue("Change to next month")).y),
                                metric("sunday-x", center(layout.getValue("Sunday")).x),
                                metric("saturday-x", center(layout.getValue("Saturday")).x),
                                metric("day-4-x", center(layout.getValue("Sunday, February 4, 2024")).x),
                                metric("day-10-x", center(layout.getValue("Saturday, February 10, 2024")).x))
                        } else emptyList()
                        val points = listOf(ProbePoint("navigation", "month-menu", null, listOf(
                            text("action", names.single(::isMenu), definition = "date.month-menu.action"),
                            number("arrows", names.count { it == "Change to previous month" || it == "Change to next month" }.toDouble(), "count", definition = "date.month-menu.arrows")) + geometry))
                        writer.submit(host.snapshot("frame-$t", "frame-$t", points))
                    }
                }
            }
        } finally { Locale.setDefault(previousLocale) }
    }
}
