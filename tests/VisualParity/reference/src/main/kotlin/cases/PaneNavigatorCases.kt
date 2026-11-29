@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.material3.adaptive.navigation.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.*
import kotlinx.coroutines.*
import kotlinx.serialization.Serializable

@Serializable data class PaneNavConfig(val behavior:String,val twoPanes:Boolean,val historyAware:Boolean,val resize:Boolean)
@ParitySuite("pane-navigator")
class PaneNavigatorCases {
    @ParityScenario("history")
    suspend fun capture(writer: CaptureWriter) {
        val config=writer.readConfig<PaneNavConfig>()
        val behavior=when(config.behavior) {
            "PopLatest" -> BackNavigationBehavior.PopLatest
            "PopUntilCurrentDestinationChange" -> BackNavigationBehavior.PopUntilCurrentDestinationChange
            "PopUntilContentChange" -> BackNavigationBehavior.PopUntilContentChange
            else -> BackNavigationBehavior.PopUntilScaffoldValueChange
        }
        val roles=listOf(ThreePaneScaffoldRole.Primary,ThreePaneScaffoldRole.Secondary,ThreePaneScaffoldRole.Tertiary)
        fun mask(v:ThreePaneScaffoldValue)=roles.mapIndexed { index,role -> if(v[role]==PaneAdaptedValue.Expanded) 1 shl index else 0 }.sum()
        ComposeHost(writer,306,140).use { host ->
            var columns by mutableIntStateOf(if(config.twoPanes) 2 else 1)
            lateinit var nav:ThreePaneScaffoldNavigator<String>
            lateinit var scope:CoroutineScope
            host.mount {
                scope=rememberCoroutineScope()
                val directive=PaneScaffoldDirective.Default.copy(maxHorizontalPartitions=columns,horizontalPartitionSpacerSize=10.dp)
                nav=rememberListDetailPaneScaffoldNavigator<String>(scaffoldDirective=directive,isDestinationHistoryAware=config.historyAware)
                Box(Modifier.fillMaxSize().background(Color.White)) {
                    ListDetailPaneScaffold(directive,nav.scaffoldState,
                        listPane={ Box(Modifier.fillMaxSize().background(Color.Red)) },
                        detailPane={ Box(Modifier.fillMaxSize().background(Color.Blue)) },
                        extraPane={ Box(Modifier.fillMaxSize().background(Color(0xff008000))) })
                }
            }
            for(frame in 0..108) {
                val time=frame*16000L
                host.advanceTo(time)
                when(frame) {
                    4 -> scope.launch { nav.navigateTo(roles[0],"A") }
                    10 -> scope.launch { nav.navigateTo(roles[2],"A") }
                    16 -> scope.launch { nav.navigateTo(roles[0],"B") }
                    22,28 -> scope.launch { nav.navigateTo(roles[0],"C") }
                    36 -> scope.launch { nav.seekBack(behavior,.24f) }
                    42 -> scope.launch { nav.seekBack(behavior,.78f) }
                    48 -> scope.launch { nav.seekBack(behavior,0f) }
                    74,92 -> scope.launch { nav.navigateBack(behavior) }
                    85 -> if(config.resize) columns=2
                }
                host.frame(time)
                if(frame !in listOf(0,7,13,19,25,33,38,44,49,55,72,80,89,99,108)) continue
                val state=nav.scaffoldState
                writer.submit(host.snapshot("frame-$frame","frame-$frame",listOf(ProbePoint("navigator","navigation",null,listOf(
                    number("pane",roles.indexOf(nav.currentDestination?.pane).toDouble(),"index"),
                    number("key",(nav.currentDestination?.contentKey?.first()?.minus('A') ?: -1).toDouble(),"index"),
                    number("layout",mask(nav.scaffoldValue).toDouble(),"mask"),number("peek",mask(nav.peekPreviousScaffoldValue(behavior)).toDouble(),"mask"),
                    number("current",mask(state.currentState).toDouble(),"mask"),number("target",mask(state.targetState).toDouble(),"mask"),
                    number("fraction",state.progressFraction.toDouble(),"ratio"),flag("predictive",state.isPredictiveBackInProgress),
                    flag("canBack",nav.canNavigateBack(behavior)))))))
            }
        }
    }
}
