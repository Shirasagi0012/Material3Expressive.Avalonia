@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class PaneKeyConfig(val rtl:Boolean,val anchored:Boolean)
@ParitySuite("pane-expansion-key")
class PaneExpansionKeyCases {
    @ParityScenario("switch")
    suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<PaneKeyConfig>()
        val anchor=PaneExpansionAnchor.Proportion(.65f)
        val strategy=ListDetailPaneScaffoldDefaults.adaptStrategies()
        fun key(first:ThreePaneScaffoldRole,second:ThreePaneScaffoldRole)=calculateThreePaneScaffoldValue(2,strategy,
            listOf(ThreePaneScaffoldDestinationItem<Unit>(first),ThreePaneScaffoldDestinationItem<Unit>(second))).paneExpansionStateKey
        val a=key(ThreePaneScaffoldRole.Primary,ThreePaneScaffoldRole.Secondary)
        val b=key(ThreePaneScaffoldRole.Primary,ThreePaneScaffoldRole.Tertiary)
        var active by mutableStateOf(a)
        lateinit var state:PaneExpansionState
        val probe=Probe()
        ComposeHost(writer,320,140).use { host ->
            host.mount {
                CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    state=rememberPaneExpansionState(key=active,anchors=listOf(anchor),initialAnchoredIndex=if(c.anchored) 0 else -1)
                    val directive=PaneScaffoldDirective.Default.copy(maxHorizontalPartitions=2,horizontalPartitionSpacerSize=12.dp)
                    val value=calculateThreePaneScaffoldValue(2,strategy,null)
                    Box(Modifier.fillMaxSize().background(Color.White)) {
                        ListDetailPaneScaffold(directive,value,listPane={Box(Modifier.fillMaxSize().background(Color.Red))},
                            detailPane={Box(Modifier.fillMaxSize().background(Color.Blue))},paneExpansionState=state,
                            paneExpansionDragHandle={Box(probe.modifier().size(4.dp,32.dp).background(Color.Black))})
                    }
                }
            }
            for(frame in 0..18) {
                val time=frame*16000L
                host.advanceTo(time)
                when(frame) {
                    2->state.setFirstPaneWidth(328)
                    4->active=b
                    6->state.setFirstPaneProportion(.73f)
                    8->active=a
                    10->active=PaneExpansionStateKey.Default
                    12->state.setFirstPaneProportion(.2f)
                    14->active=b
                    16->active=a
                }
                host.frame(time)
                val fields=probe.geometry().filter{it.name=="box" || it.name=="size"} + flag("initialAnchor",state.currentAnchor==anchor)
                writer.submit(host.snapshot("frame-$frame","frame-$frame",listOf(ProbePoint("split","divider",null,fields))))
            }
        }
    }
}
