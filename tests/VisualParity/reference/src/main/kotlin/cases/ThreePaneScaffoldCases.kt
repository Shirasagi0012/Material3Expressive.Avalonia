@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class ThreePaneConfig(val mode: String, val rtl: Boolean, val supporting: Boolean)

@ParitySuite("three-pane-scaffold")
class ThreePaneScaffoldCases {
    @ParityScenario("layout")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<ThreePaneConfig>()
        ComposeHost(writer,369,245).use { host ->
            val probes = listOf(Probe(),Probe(),Probe())
            var step by mutableIntStateOf(0)
            host.mount {
                CompositionLocalProvider(LocalLayoutDirection provides if (config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    Box(Modifier.fillMaxSize().background(Color.White).padding(start=11.dp, top=7.dp, end=17.dp, bottom=9.dp)) {
                        val density = LocalDensity.current
                        fun hinge(left: Int, width: Int): Rect = with(density) { Rect(left.dp.toPx(),0f,(left+width).dp.toPx(),245.dp.toPx()) }
                        val columns = when (config.mode) {
                            "reflow" -> if (step == 3) 2 else 1
                            "levitated" -> 1
                            else -> if (step == 4) 2 else 3
                        }
                        val directive = PaneScaffoldDirective.Default.copy(maxHorizontalPartitions=columns,
                            horizontalPartitionSpacerSize=13.dp, maxVerticalPartitions=if (step == 4) 1 else 2,
                            verticalPartitionSpacerSize=11.dp, excludedBounds=if (config.mode != "hinges") emptyList() else when (step) {
                                0 -> listOf(hinge(76,3)); 1 -> listOf(hinge(229,0)); 2 -> listOf(hinge(60,16),hinge(188,8))
                                3 -> listOf(hinge(0,44)); 4 -> listOf(hinge(295,74)); else -> listOf(hinge(0,369))
                            })
                        val strategies = when {
                            config.mode == "levitated" -> SupportingPaneScaffoldDefaults.adaptStrategies(
                                mainPaneAdaptStrategy=AdaptStrategy.Levitate(alignment=Alignment.BottomEnd,
                                    scrim={ Box(Modifier.fillMaxSize().background(Color(0x50000000))) }))
                            config.supporting -> SupportingPaneScaffoldDefaults.adaptStrategies()
                            else -> ListDetailPaneScaffoldDefaults.adaptStrategies()
                        }
                        val role = when(step) { 2 -> ThreePaneScaffoldRole.Tertiary; 4 -> ThreePaneScaffoldRole.Secondary; else -> ThreePaneScaffoldRole.Primary }
                        val value = calculateThreePaneScaffoldValue(columns,strategies,ThreePaneScaffoldDestinationItem<Unit>(role),directive.maxVerticalPartitions)
                        val primary: @Composable ThreePaneScaffoldPaneScope.() -> Unit = {
                            Box(probes[0].modifier().preferredWidth(if (step == 0) 141.dp else 260.dp).preferredHeight(101.dp)
                                .paneMargins(PaddingValues(start=6.dp,top=4.dp,end=13.dp,bottom=9.dp)).background(Color.Blue))
                        }
                        val secondary: @Composable ThreePaneScaffoldPaneScope.() -> Unit = {
                            Box(probes[1].modifier().preferredWidth(.25f).preferredHeight(74.dp).background(Color.Red))
                        }
                        val extra: (@Composable ThreePaneScaffoldPaneScope.() -> Unit)? = if (step == 3) null else
                            ({ Box(probes[2].modifier().preferredWidth(83.dp).background(Color(0xff008000))) })
                        if (config.supporting) SupportingPaneScaffold(directive,value,primary,secondary,extraPane=extra)
                        else ListDetailPaneScaffold(directive,value,secondary,primary,extraPane=extra)
                    }
                }
            }
            repeat(7) { i ->
                step = i
                if (i == 6) for (frame in 6 until 25) host.frame(frame * 16000L)
                host.frame(if (i == 6) 400000L else i * 16000L)
                val points = probes.mapIndexed { index, probe ->
                    val coords = probe.coordinates
                    val visible = coords != null && coords.isAttached && coords.size.width > 0 && coords.size.height > 0
                    val fields = listOf(flag("placed",visible)) + if (visible) probe.geometry().filter { it.name=="box" || it.name=="size" } else emptyList()
                    ProbePoint(listOf("primary","secondary","tertiary")[index],"pane",null,fields)
                }
                writer.submit(host.snapshot("step-$i","step-$i",points))
            }
        }
    }
}
