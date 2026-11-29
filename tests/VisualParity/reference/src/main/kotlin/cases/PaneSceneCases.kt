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
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import androidx.navigation3.runtime.NavEntry
import androidx.navigation3.scene.*
import androidx.navigationevent.NavigationEventDispatcher
import kotlinx.serialization.Serializable

@Serializable data class PaneSceneConfig(val supporting: Boolean, val rtl: Boolean)

@ParitySuite("pane-scene")
class PaneSceneCases {
    @ParityScenario("entries")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<PaneSceneConfig>()
        val owner = provideBackDispatcher(NavigationEventDispatcher())
        val scope = SceneStrategyScope<Int>()
        val probes = List(5) { Probe() }
        fun entry(id: Int, role: ThreePaneScaffoldRole, color: Color, group: String = "mail"): NavEntry<Int> {
            val meta = when (role) {
                ThreePaneScaffoldRole.Secondary -> ListDetailSceneStrategy.listPane(group) {
                    Box(probes[0].modifier().fillMaxSize().background(Color.Gray))
                } + SupportingPaneSceneStrategy.mainPane(group) + ListDetailSceneStrategy.preferredPaneSize(width = 74.dp)
                ThreePaneScaffoldRole.Primary -> ListDetailSceneStrategy.detailPane(group) + SupportingPaneSceneStrategy.supportingPane(group)
                ThreePaneScaffoldRole.Tertiary -> ListDetailSceneStrategy.extraPane(group) + SupportingPaneSceneStrategy.extraPane(group) +
                    ListDetailSceneStrategy.preferredPaneSize(width = .3f)
            }
            return NavEntry(id, contentKey = id, metadata = meta) { Box(probes[id].modifier().fillMaxSize().background(color)) }
        }
        val list = entry(1, ThreePaneScaffoldRole.Secondary, Color.Red)
        val detail = entry(2, ThreePaneScaffoldRole.Primary, Color.Blue)
        val extra = entry(3, ThreePaneScaffoldRole.Tertiary, Color(0xff008000))
        val foreign = entry(4, ThreePaneScaffoldRole.Primary, Color(0xff800080), "other")
        val barrier = NavEntry(0, contentKey = 0) {}
        var entries by mutableStateOf(listOf(barrier, list))
        var count by mutableIntStateOf(2)
        var single by mutableStateOf(false)
        var scene: Scene<Int>? = null
        ComposeHost(writer, 320, 144).use { host ->
            host.mount {
                CompositionLocalProvider(owner, LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    val directive = PaneScaffoldDirective.Default.copy(maxHorizontalPartitions = count, horizontalPartitionSpacerSize = 12.dp)
                    val strategy: SceneStrategy<Int> = if (c.supporting)
                        rememberSupportingPaneSceneStrategy(shouldHandleSinglePaneLayout = single, directive = directive,
                            backNavigationBehavior = BackNavigationBehavior.PopUntilContentChange)
                    else rememberListDetailSceneStrategy(shouldHandleSinglePaneLayout = single, directive = directive,
                        backNavigationBehavior = BackNavigationBehavior.PopUntilContentChange)
                    scene = with(strategy) { scope.calculateScene(entries) }
                    Box(Modifier.fillMaxSize().clipToBounds().background(Color.White)) {
                        scene?.let { selected -> key(selected.key) { selected.content() } }
                    }
                }
            }
            for (frame in 0..115) {
                val time = frame * 16000L
                host.advanceTo(time)
                when (frame) {
                    3 -> entries = listOf(barrier, list, detail)
                    8 -> entries = listOf(barrier, list, detail, extra)
                    46 -> entries = listOf(barrier, list, detail, foreign, extra)
                    50 -> entries = listOf(barrier, list, detail, foreign)
                    56 -> entries = listOf(barrier, list, detail)
                    60 -> count = 1
                    64 -> single = true
                    68 -> entries = listOf(barrier, list)
                }
                host.frame(time)
                if (frame !in listOf(0, 3, 8, 9, 11, 18, 34, 45, 46, 50, 56, 60, 64, 68, 72, 90, 115)) continue
                val points = mutableListOf(ProbePoint("scene", "stack", null, listOf(
                    number("entries", (scene?.entries?.size ?: 0).toDouble(), "count"),
                    number("previous", (scene?.previousEntries?.size ?: 0).toDouble(), "count"),
                    number("lastPrevious", (scene?.previousEntries?.lastOrNull()?.contentKey as? Int ?: -1).toDouble(), "key")
                )))
                probes.forEachIndexed { i, probe ->
                    val coords = probe.coordinates
                    if (coords != null && coords.isAttached && coords.size.width > 0)
                        points.add(ProbePoint("entry-$i", "content", null, probe.geometry().filter { it.name == "box" }))
                }
                writer.submit(host.snapshot("frame-$frame", "frame-$frame", points))
            }
        }
    }
}
