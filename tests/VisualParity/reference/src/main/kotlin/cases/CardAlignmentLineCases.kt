@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.AlignmentLine
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.layout.VerticalAlignmentLine
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class CardAlignmentLineConfig(val rtl: Boolean, val weighted: Boolean)

@ParitySuite("card-alignment-line")
class CardAlignmentLineCases {
    @ParityScenario("layout")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<CardAlignmentLineConfig>()
        ComposeHost(writer, 320, 224).use { host ->
            val column = Probe()
            val first = Probe()
            val second = Probe()
            val marker = Probe()
            val third = Probe()
            val line = VerticalAlignmentLine(::minOf)
            var step by mutableIntStateOf(0)
            host.mount {
                val rtl = if (step == 4) !c.rtl else c.rtl
                CompositionLocalProvider(LocalLayoutDirection provides if (rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    Box(Modifier.fillMaxSize().background(Color.White)) {
                        Column(column.modifier().heightIn(max = 92.dp)) {
                            val density = LocalDensity.current
                            Layout(content = { Box(Modifier.size(52.dp, 16.dp).background(Color.Blue)) },
                                modifier = first.modifier().alignBy(line)) { children, constraints ->
                                val child = children.single().measure(constraints)
                                val offset = (if (step == 0) 6.dp else 28.25.dp).roundToPx()
                                layout(child.width, child.height, mapOf(line to offset)) { child.place(0, 0) }
                            }
                            val weight = if (c.weighted) Modifier.weight(1f) else Modifier
                            val relative = if (step >= 3) Modifier else Modifier.alignBy {
                                it.measuredWidth - with(density) { 4.dp.roundToPx() }
                            }
                            Box(second.modifier().then(weight).then(relative)) {
                                Box(marker.modifier().size(if (step < 2) 24.dp else 40.dp, 18.dp).background(Color(0xff008000)))
                            }
                            Box(third.modifier().alignBy {
                                if (step < 2) AlignmentLine.Unspecified else with(density) { (-3.25).dp.roundToPx() }
                            }.size(32.dp, 12.dp).background(Color.Magenta))
                        }
                    }
                }
            }
            host.frame(-1000); host.frame(0)
            fun sample(id: String) {
                fun box(name: String, probe: Probe) = ProbePoint(name, name, null,
                    probe.geometry().filter { it.name == "box" || it.name == "size" })
                writer.submit(host.snapshot(id, id, listOf(box("column", column), box("first", first),
                    box("weighted-box", second), box("marker", marker), box("third", third))))
            }
            sample("initial")
            for (i in 1..4) {
                host.advanceTo(i * 16000L - 1000)
                step = i
                host.frame(i * 16000L); sample("step-$i")
            }
        }
    }
}
