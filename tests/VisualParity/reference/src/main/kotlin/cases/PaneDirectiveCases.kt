@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
@file:Suppress("DEPRECATION")
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.material3.adaptive.navigationsuite.NavigationSuiteScaffoldDefaults
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class PaneDirectiveConfig(val dense: Boolean, val tabletop: Boolean, val policy: String, val largeWidths: Boolean)

@ParitySuite("pane-scaffold-directive")
class PaneDirectiveCases {
    @ParityScenario("classify")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<PaneDirectiveConfig>()
        val hinges = listOf(HingeInfo(Rect(24f,0f,24f,90f), false,true,true,false),
            HingeInfo(Rect(30f,0f,34f,90f), true,true,false,true), HingeInfo(Rect(0f,54f,90f,56f), false,false,true,true))
        val posture = Posture(config.tabletop, hinges)
        val sizes = listOf(599.75f to 480f, 600f to 900f, 840f to 899.75f, 1199.75f to 900f, 1200f to 480f, 1600f to 420f)
        val policy = when (config.policy) {
            "AvoidSeparating" -> HingePolicy.AvoidSeparating
            "AlwaysAvoid" -> HingePolicy.AlwaysAvoid
            "AvoidOccluding" -> HingePolicy.AvoidOccluding
            else -> HingePolicy.NeverAvoid
        }
        ComposeHost(writer,24,24).use { host ->
            var size by mutableStateOf(sizes.first())
            lateinit var info: WindowAdaptiveInfo
            lateinit var directive: PaneScaffoldDirective
            host.mount {
                val original = LocalWindowInfo.current
                val window = object : WindowInfo by original {
                    override val containerSize = IntSize((size.first * ComposeHost.RenderScale).toInt(), (size.second * ComposeHost.RenderScale).toInt())
                }
                CompositionLocalProvider(LocalWindowInfo provides window) {
                    val current = if (config.largeWidths) currentWindowAdaptiveInfoV2() else currentWindowAdaptiveInfo(false)
                    info = WindowAdaptiveInfo(current.windowSizeClass, posture)
                    directive = if (config.dense) calculatePaneScaffoldDirectiveWithTwoPanesOnMediumWidth(info, policy)
                        else calculatePaneScaffoldDirective(info, policy)
                    Box(Modifier.fillMaxSize().background(Color.White))
                }
            }
            sizes.forEachIndexed { i, next ->
                size = next
                host.frame(i * 16000L)
                val width = when (info.windowSizeClass.minWidthDp) { 0 -> "Compact"; 600 -> "Medium"; 840 -> "Expanded"; 1200 -> "Large"; else -> "ExtraLarge" }
                writer.submit(host.snapshot("size-$i","size-$i",listOf(ProbePoint("directive","layout",null,listOf(
                    text("widthClass",width), number("columns",directive.maxHorizontalPartitions.toDouble(),"count"),
                    number("rows",directive.maxVerticalPartitions.toDouble(),"count"), number("columnGap",directive.horizontalPartitionSpacerSize.value.toDouble(),"dip"),
                    number("rowGap",directive.verticalPartitionSpacerSize.value.toDouble(),"dip"), number("preferredWidth",directive.defaultPanePreferredWidth.value.toDouble(),"dip"),
                    number("preferredHeight",directive.defaultPanePreferredHeight.value.toDouble(),"dip"), text("excludedLefts",directive.excludedBounds.joinToString(",") { it.left.toInt().toString() }),
                    text("navigation", NavigationSuiteScaffoldDefaults.navigationSuiteType(info).toString())))), image=false))
            }
        }
    }
}
