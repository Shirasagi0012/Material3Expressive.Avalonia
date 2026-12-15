@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
@file:Suppress("INVISIBLE_MEMBER", "INVISIBLE_REFERENCE")
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.draw.shadow
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.RectangleShape
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class PaneOutlineConfig(val rtl: Boolean)

@ParitySuite("pane-outline")
class PaneOutlineCases {
    @ParityScenario("outline")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<PaneOutlineConfig>()
        val probe = Probe()
        var shape by mutableStateOf<Shape>(RoundedCornerShape(18.dp))
        var directive by mutableStateOf(PaneScaffoldDirective.Default.copy(
            defaultPanePreferredWidth = 100.dp, defaultPanePreferredHeight = 100.dp))
        ComposeHost(writer, 240, 180).use { host ->
            host.mount {
                CompositionLocalProvider(LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    val strategies = ListDetailPaneScaffoldDefaults.adaptStrategies(
                        detailPaneAdaptStrategy = AdaptStrategy.Levitate(alignment = Alignment.Center))
                    val value = calculateThreePaneScaffoldValue(1, strategies,
                        ThreePaneScaffoldDestinationItem<Unit>(ThreePaneScaffoldRole.Primary))
                    ListDetailPaneScaffold(directive, value,
                        listPane = { Box(Modifier.fillMaxSize().background(Color.White)) },
                        detailPane = {
                            // Pinned AndroidX Pane.kt, stationary levitated branch. Pinned
                            // Core AnimatedPane has no shape argument. Exercise just the
                            // actual shadow and clip modifiers on the scaffold's pane slot.
                            Box(probe.modifier().fillMaxSize()
                                .shadow(AnimatedPaneDefaults.ShadowElevation, shape)
                                .clipToBounds().clip(shape).background(Color.Blue))
                        })
                }
            }
            fun sample(id: String, time: Long, change: (() -> Unit)? = null) {
                if (change != null) {
                    host.advanceTo(time)
                    change()
                    writer.record(time, "mutation", id)
                }
                host.frame(time)
                val bounds = probe.geometry().filter { it.name == "box" || it.name == "size" }
                writer.submit(host.snapshot(id, id, listOf(ProbePoint("content", "pane", null, bounds))))
            }
            fun cut(start: CornerSize) = CutCornerShape(start, CornerSize(8.dp), CornerSize(16.dp), CornerSize(4.dp))
            sample("rounded", 0)
            sample("cut", 16000) { shape = cut(CornerSize(40.dp)) }
            sample("relative", 32000) { shape = cut(CornerSize(75)) }
            sample("resized", 48000) {
                directive = directive.copy(defaultPanePreferredWidth = 136.dp, defaultPanePreferredHeight = 76.dp)
            }
            sample("rectangle", 64000) { shape = RectangleShape }
        }
    }
}
