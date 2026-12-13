@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
@file:Suppress("INVISIBLE_MEMBER", "INVISIBLE_REFERENCE")
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class PaneResizeConfig(val edge:String, val rtl:Boolean, val handle:Boolean)
@ParitySuite("pane-resize")
class PaneResizeCases {
    @ParityScenario("resize")
    suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<PaneResizeConfig>()
        val edge=DockedEdge.valueOf(c.edge)
        val probe=Probe()
        lateinit var state: DragToResizeState
        ComposeHost(writer,240,180).use { host ->
            host.mount {
                CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    state=rememberDragToResizeState(edge,54.dp,150.dp)
                    val strategies=ListDetailPaneScaffoldDefaults.adaptStrategies(
                        detailPaneAdaptStrategy=AdaptStrategy.Levitate(alignment=Alignment.Center,dragToResizeState=state))
                    val directive=PaneScaffoldDirective.Default.copy(defaultPanePreferredWidth=100.dp,defaultPanePreferredHeight=100.dp)
                    val value=calculateThreePaneScaffoldValue(1,strategies,ThreePaneScaffoldDestinationItem<Unit>(ThreePaneScaffoldRole.Primary))
                    ListDetailPaneScaffold(directive,value,listPane={ Box(Modifier.fillMaxSize().background(Color.White)) },
                        detailPane={ AnimatedPane(dragToResizeHandle=if(c.handle) {
                            { Box(Modifier.fillMaxWidth().height(20.dp).background(Color(0xff008000))) }
                        } else null) { Box(probe.modifier().fillMaxSize().background(Color.Blue)) } })
                }
            }
            val horizontal=edge==DockedEdge.Start || edge==DockedEdge.End
            for(i in 0..138) {
                val time=i*16000L
                host.advanceTo(time)
                val delta=when(i){4->8f;5,6->21f;else->0f}
                val p=Offset(120f+(if(horizontal) delta else 0f),(if(c.handle) 50f else 90f)+(if(horizontal) 0f else delta))
                if(i in listOf(1,4,5,12)) host.input("move",p)
                if(i in listOf(2,13,43,76,111)) host.input("down",p)
                if(i in listOf(6,14,44,77,112)) host.input("up",p)
                host.frame(time)
                if(i !in listOf(0,4,5,6,14,16,20,35,44,49,69,77,84,110,113,138)) continue
                val values = probe.geometry().filter { it.name=="box" || it.name=="size" } + listOf(
                    number("rawSize", state.size.toDouble(), "px"), text("mode", state.state.name))
                writer.submit(host.snapshot("frame-$i","frame-$i",listOf(ProbePoint("content","pane",null,values))))
            }
        }
    }
}
