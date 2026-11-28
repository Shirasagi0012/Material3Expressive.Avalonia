@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.AlignmentLine
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class MinimumComponentConfig(val rtl: Boolean, val tight: Boolean, val initiallyDisabled: Boolean, val flexible: Boolean = false)

@ParitySuite("minimum-interactive-component")
class MinimumInteractiveComponentCases {
    @ParityScenario("layout") suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<MinimumComponentConfig>()
        ComposeHost(writer, 200, 140).use { host ->
            val outer = Probe(); val marker = Probe()
            var minimum by mutableStateOf(if (c.initiallyDisabled) 0.dp else 48.dp)
            var width by mutableStateOf(17.25.dp)
            var left = AlignmentLine.Unspecified; var top = AlignmentLine.Unspecified
            host.mount {
                CompositionLocalProvider(LocalMinimumInteractiveComponentSize provides minimum,
                    LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    Box(Modifier.fillMaxSize().background(Color.White)) {
                        val limit = if (c.tight) Modifier.sizeIn(maxWidth = 29.dp, maxHeight = 25.dp) else Modifier
                        Layout(modifier = outer.modifier().then(limit), content = {
                            Box(Modifier.minimumInteractiveComponentSize().then(marker.modifier()).size(width, 13.dp).background(Color.Blue))
                        }) { measurables, constraints ->
                            val p = measurables.single().measure(constraints)
                            left = p[MinimumInteractiveLeftAlignmentLine]
                            top = p[MinimumInteractiveTopAlignmentLine]
                            layout(p.width, p.height) { p.place(0, 0) }
                        }
                    }
                }
            }
            host.frame(0)
            fun sample(id: String) {
                fun box(name: String, probe: Probe) = ProbePoint(name, name, null, probe.geometry().filter { it.name == "box" || it.name == "size" })
                val readings = mutableListOf(flag("defined", left != AlignmentLine.Unspecified, definition = "minimum-size.line-present"))
                if (left != AlignmentLine.Unspecified) {
                    readings.add(number("left", left / ComposeHost.RenderScale.toDouble(), "dip", definition = "minimum-size.left"))
                    readings.add(number("top", top / ComposeHost.RenderScale.toDouble(), "dip", definition = "minimum-size.top"))
                }
                writer.submit(host.snapshot(id, id, listOf(box("outer", outer), box("content", marker), ProbePoint("lines", "alignment", null, readings))))
            }
            sample("initial")
            for (i in 1..4) {
                host.advanceTo(i * 16000L)
                when (i) { 1 -> minimum = 63.25.dp; 2 -> minimum = 0.dp; 3 -> width = 38.5.dp; 4 -> minimum = 20.dp }
                host.frame(i * 16000L); sample("step-$i")
            }
        }
    }
}
