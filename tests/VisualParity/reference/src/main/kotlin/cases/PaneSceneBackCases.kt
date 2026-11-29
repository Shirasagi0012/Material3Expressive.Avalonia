@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.material3.adaptive.navigation.BackNavigationBehavior
import androidx.compose.material3.adaptive.navigation3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import androidx.navigation3.runtime.NavEntry
import androidx.navigation3.scene.*
import androidx.navigationevent.NavigationEventDispatcher
import kotlinx.serialization.Serializable

@Serializable data class PaneSceneBackConfig(val partitions: Int, val supporting: Boolean)

@ParitySuite("pane-scene-back")
class PaneSceneBackCases {
    @ParityScenario("gesture")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<PaneSceneBackConfig>()
        val dispatcher = NavigationEventDispatcher()
        val input = BackGestureInput()
        dispatcher.addInput(input)
        val owner = provideBackDispatcher(dispatcher)
        var motion: (() -> Float)? = null
        fun entry(id: Int, meta: Map<String, Any>, color: Color) = NavEntry(id, contentKey = id,
            metadata = meta + ListDetailSceneStrategy.preferredPaneSize(width = 80.dp)) {
            val scope = if (c.supporting) LocalSupportingPaneSceneScope.current!!.scaffoldTransitionScope
                else LocalListDetailSceneScope.current!!.scaffoldTransitionScope
            motion = { scope.motionProgress }
            Box(Modifier.fillMaxSize().background(color))
        }
        val extra = entry(3, ListDetailSceneStrategy.extraPane() + SupportingPaneSceneStrategy.extraPane(), Color(0xff008000))
        var entries by mutableStateOf(listOf(
            entry(1, ListDetailSceneStrategy.listPane() + SupportingPaneSceneStrategy.supportingPane(), Color.Red),
            entry(2, ListDetailSceneStrategy.detailPane() + SupportingPaneSceneStrategy.mainPane(), Color.Blue), extra, extra))
        var pops = 0
        // Supply the real scene's per-entry pop callback while isolating it from NavDisplay decorators.
        @Suppress("INVISIBLE_REFERENCE", "INVISIBLE_MEMBER")
        val scope = SceneStrategyScope<Int>(onBack = { pops++; entries = entries.dropLast(1) })
        ComposeHost(writer, 320, 144).use { host ->
            host.mount {
                CompositionLocalProvider(owner) {
                    val directive = PaneScaffoldDirective.Default.copy(maxHorizontalPartitions = c.partitions, horizontalPartitionSpacerSize = 8.dp)
                    val strategy: SceneStrategy<Int> = if (c.supporting)
                        rememberSupportingPaneSceneStrategy(shouldHandleSinglePaneLayout = true, directive = directive,
                            backNavigationBehavior = BackNavigationBehavior.PopUntilContentChange)
                    else rememberListDetailSceneStrategy(shouldHandleSinglePaneLayout = true, directive = directive,
                        backNavigationBehavior = BackNavigationBehavior.PopUntilContentChange)
                    val scene = with(strategy) { scope.calculateScene(entries) }!!
                    Box(Modifier.fillMaxSize().clipToBounds().background(Color.White)) { key(scene.key) { scene.content() } }
                }
            }
            for (frame in 0..100) {
                val time = frame * 16000L
                host.advanceTo(time)
                when(frame) {
                    3, 50 -> input.start()
                    6 -> input.move(.25f)
                    9 -> input.move(1f)
                    12 -> input.cancel()
                    53 -> input.move(.5f)
                    56 -> input.finish()
                }
                host.scheduler.runCurrent()
                host.frame(time)
                if (frame !in listOf(0, 4, 7, 10, 13, 18, 49, 51, 54, 57, 65, 100)) continue
                writer.submit(host.snapshot("frame-$frame", "frame-$frame", listOf(ProbePoint("scene", "back", null, listOf(
                    number("stack", entries.size.toDouble(), "count"), number("pops", pops.toDouble(), "count"),
                    number("motion", motion!!().toDouble(), "fraction")
                )))))
            }
        }
    }
}
