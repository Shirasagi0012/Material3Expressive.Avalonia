@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.RectRulers
import androidx.compose.ui.layout.RulerScope
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class PaneMarginConfig(val rtl: Boolean, val twoPanes: Boolean)

@ParitySuite("pane-margin-rulers")
class PaneMarginRulerCases {
    @ParityScenario("placement")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<PaneMarginConfig>()
        val safe = RectRulers()
        val toolbar = RectRulers()
        val probes = listOf(Probe(), Probe())
        val count = if (c.twoPanes) 2 else 1
        val directive = PaneScaffoldDirective.Default.copy(maxHorizontalPartitions = count,
            defaultPanePreferredWidth = 105.dp, horizontalPartitionSpacerSize = 14.dp)
        val value = calculateThreePaneScaffoldValue(count, ListDetailPaneScaffoldDefaults.adaptStrategies(), null)
        var step by mutableIntStateOf(0)
        fun Modifier.provide(block: RulerScope.() -> Unit) = layout { measurable, constraints ->
            val child = measurable.measure(constraints)
            layout(child.width, child.height, rulers = block) { child.place(0, 0) }
        }
        ComposeHost(writer, 320, 160).use { host ->
            host.mount {
                CompositionLocalProvider(LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    val padding = if (step < 3) PaddingValues(13.dp, 7.dp, 9.dp, 11.dp) else PaddingValues(28.dp, 12.dp, 4.dp, 2.dp)
                    Box(Modifier.fillMaxSize().background(Color.White).provide {
                        if (step < 5) {
                            safe.left provides 36.375.dp.toPx()
                            safe.top provides 21.125.dp.toPx()
                            safe.right provides coordinates.size.width - 32.dp.toPx()
                            safe.bottom provides coordinates.size.height - 18.5.dp.toPx()
                        }
                    }.padding(padding)) {
                        Box(Modifier.fillMaxSize().provide {
                            if (step >= 1) {
                                toolbar.left provides 3.dp.toPx()
                                toolbar.top provides 40.dp.toPx()
                                toolbar.right provides coordinates.size.width - 10.dp.toPx()
                                toolbar.bottom provides coordinates.size.height - 1.dp.toPx()
                            }
                            if (step in 2..3) {
                                safe.top provides 10.dp.toPx()
                                safe.right provides coordinates.size.width - 55.dp.toPx()
                            }
                        }.padding(8.dp, 6.dp, 7.dp, 4.dp)) {
                            ListDetailPaneScaffold(directive, value, listPane = {
                                Box(probes[1].modifier().paneMargins(safe).background(Color.Red))
                            }, detailPane = {
                                val fixed = PaddingValues(7.25.dp, 5.dp, 12.dp, 9.dp)
                                val margins = if (step == 6) Modifier.paneMargins(fixed) else Modifier.paneMargins(fixed, safe, toolbar)
                                Box(probes[0].modifier().then(margins).background(Color.Blue))
                            })
                        }
                    }
                }
            }
            for (i in 0..6) {
                step = i
                host.frame(i * 16000L)
                val points = probes.take(count).mapIndexed { index, probe ->
                    ProbePoint(if (index == 0) "detail" else "list", "pane", null, probe.geometry().filter { it.name == "box" })
                }
                writer.submit(host.snapshot("step-$i", "step-$i", points))
            }
        }
    }
}
