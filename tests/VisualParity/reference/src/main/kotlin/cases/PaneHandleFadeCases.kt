@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.coroutines.*
import kotlinx.serialization.Serializable

@Serializable data class PaneHandleFadeConfig(val rtl: Boolean)

@ParitySuite("pane-handle-fade")
class PaneHandleFadeCases {
    @ParityScenario("seek")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<PaneHandleFadeConfig>()
        val directive = PaneScaffoldDirective.Default.copy(maxHorizontalPartitions = 2,
            horizontalPartitionSpacerSize = 12.dp, defaultPanePreferredWidth = 68.dp)
        val strategies = ListDetailPaneScaffoldDefaults.adaptStrategies()
        fun pair(other: ThreePaneScaffoldRole) = calculateThreePaneScaffoldValue(2, strategies,
            listOf(ThreePaneScaffoldDestinationItem<Unit>(ThreePaneScaffoldRole.Primary),
                ThreePaneScaffoldDestinationItem<Unit>(other)))
        val initial = pair(ThreePaneScaffoldRole.Secondary)
        val next = pair(ThreePaneScaffoldRole.Tertiary)
        val state = MutableThreePaneScaffoldState(initial)
        val marker = Probe()
        lateinit var scope: CoroutineScope
        ComposeHost(writer, 320, 140).use { host ->
            host.mount {
                scope = rememberCoroutineScope()
                CompositionLocalProvider(LocalLayoutDirection provides if (config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    Box(Modifier.fillMaxSize().background(Color.White)) {
                        ListDetailPaneScaffold(directive, state, listPane = { Box(Modifier.fillMaxSize()) },
                            detailPane = { Box(Modifier.fillMaxSize()) }, extraPane = { Box(Modifier.fillMaxSize()) },
                            paneExpansionDragHandle = {
                                Box(Modifier.paneExpansionDraggable(it, 48.dp, remember { MutableInteractionSource() }),
                                    contentAlignment = Alignment.Center) {
                                    Box(marker.modifier().size(6.dp, 32.dp).background(Color.Black))
                                }
                            })
                    }
                }
            }
            for (frame in 0..16) {
                val time = frame * 16000L
                host.advanceTo(time)
                when (frame) {
                    2 -> scope.launch { state.seekTo(.15f, next) }
                    4 -> scope.launch { state.seekTo(.35f) }
                    6 -> scope.launch { state.seekTo(.6f) }
                    8 -> scope.launch { state.seekTo(.2f) }
                    10 -> scope.launch { state.snapTo(next) }
                    12 -> scope.launch { state.seekTo(.25f, initial) }
                    14 -> scope.launch { state.snapTo(initial) }
                }
                host.frame(time)
                writer.submit(host.snapshot("frame-$frame", "frame-$frame", listOf(
                    ProbePoint("handle", "marker", null, marker.geometry().filter { it.name == "box" }))))
            }
        }
    }
}
