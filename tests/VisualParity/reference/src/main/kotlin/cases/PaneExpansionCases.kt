@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.*
import kotlinx.coroutines.*
import kotlinx.serialization.Serializable

@Serializable data class PaneExpansionConfig(val rtl: Boolean, val anchored: Boolean)

@ParitySuite("pane-expansion")
class PaneExpansionCases {
    @ParityScenario("expand")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<PaneExpansionConfig>()
        ComposeHost(writer,321,160).use { host ->
            val probe = Probe()
            val anchors = listOf(PaneExpansionAnchor.Proportion(.31f),PaneExpansionAnchor.Offset.fromEnd(43.dp))
            lateinit var state: PaneExpansionState
            lateinit var scope: CoroutineScope
            host.mount {
                scope = rememberCoroutineScope()
                CompositionLocalProvider(LocalLayoutDirection provides if(config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    state = rememberPaneExpansionState(anchors=anchors,initialAnchoredIndex=if(config.anchored) 0 else -1)
                    val hinge = with(LocalDensity.current) { Rect(107.dp.toPx(),0f,114.dp.toPx(),160.dp.toPx()) }
                    val directive = PaneScaffoldDirective.Default.copy(maxHorizontalPartitions=2,horizontalPartitionSpacerSize=13.dp,excludedBounds=listOf(hinge))
                    val value = calculateThreePaneScaffoldValue(2,ListDetailPaneScaffoldDefaults.adaptStrategies(),null)
                    Box(Modifier.fillMaxSize().background(Color.White)) {
                        ListDetailPaneScaffold(directive,value,
                            listPane={ Box(Modifier.fillMaxSize().background(Color.Red)) },
                            detailPane={ Box(Modifier.fillMaxSize().background(Color.Blue)) },
                            paneExpansionState=state,
                            paneExpansionDragHandle={ Box(probe.modifier().size(5.dp,33.dp).background(Color.Black)) })
                    }
                }
            }
            for(frame in 0..36) {
                val time = frame * 16000L
                host.advanceTo(time)
                if(config.anchored) {
                    if(frame == 2) scope.launch { state.animateTo(anchors[1],75f) }
                } else when(frame) {
                    1 -> state.setFirstPaneWidth(327)
                    2 -> state.setFirstPaneProportion(.37f)
                    3 -> state.setFirstPaneWidth(0)
                    4 -> state.setFirstPaneProportion(1f)
                    5 -> state.setFirstPaneWidth(9000)
                    6 -> state.clear()
                }
                host.frame(time)
                if(frame > 7 && frame !in listOf(12,20,36)) continue
                val fields = probe.geometry().filter { it.name=="box" || it.name=="size" } +
                    listOf(flag("unspecified",state.isUnspecified()),flag("endAnchor",state.currentAnchor == anchors[1]))
                writer.submit(host.snapshot("frame-$frame","frame-$frame",listOf(ProbePoint("divider","handle",null,fields))))
            }
        }
    }
}
