@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.coroutines.*
import kotlinx.serialization.Serializable

@Serializable data class AnimatedPaneConfig(val mode:String,val rtl:Boolean)
@ParitySuite("animated-pane")
class AnimatedPaneCases {
    @ParityScenario("motion")
    suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<AnimatedPaneConfig>()
        val columns=if(c.mode=="middle") 2 else 1
        val directive=PaneScaffoldDirective.Default.copy(maxHorizontalPartitions=columns,horizontalPartitionSpacerSize=12.dp,
            defaultPanePreferredWidth=72.dp,defaultPanePreferredHeight=80.dp)
        val strategies=if(c.mode=="modal") ListDetailPaneScaffoldDefaults.adaptStrategies(
            detailPaneAdaptStrategy=AdaptStrategy.Levitate(alignment=Alignment.Center,scrim={Box(Modifier.fillMaxSize().background(Color(0x40000000)))}))
            else ListDetailPaneScaffoldDefaults.adaptStrategies()
        val initial=calculateThreePaneScaffoldValue(columns,strategies,listOf(ThreePaneScaffoldDestinationItem<Unit>(ThreePaneScaffoldRole.Tertiary),
            ThreePaneScaffoldDestinationItem<Unit>(ThreePaneScaffoldRole.Secondary)))
        val target=calculateThreePaneScaffoldValue(if(c.mode=="middle") 3 else columns,strategies,
            ThreePaneScaffoldDestinationItem<Unit>(ThreePaneScaffoldRole.Primary))
        val state=MutableThreePaneScaffoldState(initial)
        ComposeHost(writer,300,150).use { host ->
            lateinit var scope:CoroutineScope
            host.mount {
                scope=rememberCoroutineScope()
                CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    Box(Modifier.fillMaxSize().clipToBounds().background(Color.White)) {
                        ListDetailPaneScaffold(directive,state,
                            listPane={ AnimatedPane { Box(Modifier.fillMaxSize().background(Color.Red)) } },
                            detailPane={ AnimatedPane { Box(Modifier.fillMaxSize().background(Color.Blue)) } },
                            extraPane={ AnimatedPane { Box(Modifier.fillMaxSize().background(Color(0xff008000))) } })
                    }
                }
            }
            for(i in 0..94) {
                val time=i*16000L
                host.advanceTo(time)
                when(i) {
                    3 -> scope.launch { state.animateTo(target) }
                    9 -> if(c.mode=="interrupt") scope.launch { state.animateTo(initial) }
                    43 -> scope.launch { state.seekTo(.35f,if(c.mode=="interrupt") target else initial) }
                    47 -> scope.launch { state.seekTo(.72f) }
                    52 -> scope.launch { state.animateTo() }
                }
                host.frame(time)
                if(i !in listOf(0,3,4,6,9,12,19,32,41,45,50,54,62,94)) continue
                writer.submit(host.snapshot("frame-$i","frame-$i",listOf(ProbePoint("motion","scaffold",null,listOf(
                    number("progress",state.progressFraction.toDouble(),"ratio"),flag("idle",state.currentState==state.targetState))))))
            }
        }
    }
}
