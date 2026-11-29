@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.interaction.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class PaneGestureConfig(val mode: String,val rtl: Boolean)
@ParitySuite("pane-expansion-gesture")
class PaneExpansionGestureCases {
    @ParityScenario("drag")
    suspend fun capture(writer: CaptureWriter) {
        val config=writer.readConfig<PaneGestureConfig>()
        val empty=PlatformContext.Empty()
        val desktop=object:PlatformContext by empty {
            override val viewConfiguration=object:ViewConfiguration by empty.viewConfiguration {
                override val touchSlop=18f*ComposeHost.RenderScale
                override val maximumFlingVelocity=8000f*ComposeHost.RenderScale
            }
        }
        ComposeHost(writer,320,140,desktop).use { host ->
            val probe=Probe()
            val anchors=listOf(PaneExpansionAnchor.Proportion(.5f),PaneExpansionAnchor.Offset.fromEnd(40.dp),PaneExpansionAnchor.Offset.fromStart(40.dp))
            val anchored=config.mode=="anchors"
            val events=mutableListOf<Interaction>()
            lateinit var state:PaneExpansionState
            host.mount {
                CompositionLocalProvider(LocalLayoutDirection provides if(config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    val source=remember { MutableInteractionSource() }
                    LaunchedEffect(source) { source.interactions.collect { events.add(it) } }
                    state=rememberPaneExpansionState(anchors=if(anchored) anchors else emptyList(),initialAnchoredIndex=if(anchored) 0 else -1,
                        consumeDragDelta={ if(config.mode=="consume") it*.5f else it })
                    val directive=PaneScaffoldDirective.Default.copy(maxHorizontalPartitions=2,horizontalPartitionSpacerSize=12.dp)
                    val value=calculateThreePaneScaffoldValue(2,ListDetailPaneScaffoldDefaults.adaptStrategies(),null)
                    Box(Modifier.fillMaxSize().background(Color.White)) {
                        ListDetailPaneScaffold(directive,value,
                            listPane={ Box(Modifier.fillMaxSize().background(Color.Red)) },
                            detailPane={ Box(Modifier.fillMaxSize().background(Color.Blue)) },
                            paneExpansionState=state,paneExpansionDragHandle={
                                Box(probe.modifier().paneExpansionDraggable(it,48.dp,source),contentAlignment=Alignment.Center) {
                                    Box(Modifier.size(4.dp,36.dp).background(Color.Black))
                                }
                            })
                    }
                }
            }
            if(!anchored) state.setFirstPaneProportion(.5f)
            for(frame in 0..42) {
                val time=frame*16000L
                host.advanceTo(time)
                val sign=if(config.rtl) -1 else 1
                val end=if(config.mode=="edge") 159 else 62
                fun point(distance:Int)=Offset((160+distance*sign).toFloat(),70f)
                when(frame) {
                    1 -> { host.input("move",point(0)); host.input("down",point(0)) }
                    2 -> host.input("move",point(15))
                    3 -> host.input("move",point(37))
                    4 -> host.input("move",point(end))
                    5 -> host.input("up",point(end))
                }
                host.frame(time)
                if(frame>8 && frame !in listOf(16,24,42)) continue
                val fields=probe.geometry().filter { it.name=="box" || it.name=="size" } + listOf(
                    number("starts",events.filterIsInstance<DragInteraction.Start>().size.toDouble(),"count"),
                    number("stops",events.filterIsInstance<DragInteraction.Stop>().size.toDouble(),"count"),
                    number("anchor",anchors.indexOf(state.currentAnchor).toDouble(),"index"))
                writer.submit(host.snapshot("frame-$frame","frame-$frame",listOf(ProbePoint("divider","handle",null,fields))))
            }
        }
    }
}
