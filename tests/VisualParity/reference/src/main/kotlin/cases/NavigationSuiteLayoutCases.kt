@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.navigationsuite.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch
import kotlinx.serialization.Serializable

@Serializable data class NavigationSuiteLayoutConfig(val kind: String, val rtl: Boolean, val alignment: String, val reverse: Boolean)

@ParitySuite("navigation-suite-layout")
class NavigationSuiteLayoutCases {
    @ParityScenario("layout")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<NavigationSuiteLayoutConfig>()
        val kind = when (c.kind) {
            "ShortNavigationBarCompact" -> NavigationSuiteType.ShortNavigationBarCompact
            "ShortNavigationBarMedium" -> NavigationSuiteType.ShortNavigationBarMedium
            "NavigationBar" -> NavigationSuiteType.NavigationBar
            "WideNavigationRailCollapsed" -> NavigationSuiteType.WideNavigationRailCollapsed
            "WideNavigationRailExpanded" -> NavigationSuiteType.WideNavigationRailExpanded
            else -> NavigationSuiteType.None
        }
        val bottom = c.kind.contains("NavigationBar")
        ComposeHost(writer, 241, 167).use { host ->
            lateinit var state: NavigationSuiteScaffoldState
            lateinit var scope: CoroutineScope
            val nav = Probe()
            val body = Probe()
            val primary = Probe()
            host.mount {
                state = rememberNavigationSuiteScaffoldState()
                scope = rememberCoroutineScope()
                CompositionLocalProvider(LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    Box(Modifier.fillMaxSize(), propagateMinConstraints = true) {
                        NavigationSuiteScaffoldLayout(navigationSuite = {
                            if (kind != NavigationSuiteType.None) Box(nav.modifier()
                                .size(if (bottom) 241.dp else 53.25.dp, if (bottom) 41.75.dp else 167.dp).background(Color.Blue))
                        }, navigationSuiteType = kind, state = state,
                            primaryActionContent = { Box(primary.modifier().size(23.25.dp, 18.75.dp).background(Color.Red)) },
                            primaryActionContentHorizontalAlignment = when (c.alignment) {
                                "Start" -> Alignment.Start
                                "Center" -> Alignment.CenterHorizontally
                                else -> Alignment.End
                            }) { Box(body.modifier().fillMaxSize().background(Color(0xff008000))) }
                    }
                }
            }
            fun box(name: String, probe: Probe) = ProbePoint(name, name, null, probe.geometry().filter { it.name == "box" || it.name == "size" })
            for (t in 0L..1392000L step 16000L) {
                host.advanceTo(t)
                when (t) {
                    16000L -> scope.launch { state.hide() }
                    112000L -> if (c.reverse) scope.launch { state.toggle() }
                    624000L -> scope.launch { state.snapTo(NavigationSuiteScaffoldValue.Hidden) }
                    704000L -> scope.launch { state.show() }
                }
                host.frame(t)
                if (t in listOf(0L, 16000L, 32000L, 64000L, 112000L, 160000L, 320000L, 608000L, 656000L, 704000L, 896000L, 1040000L, 1392000L)) {
                    val points = mutableListOf(box("body", body), ProbePoint("state", "suite", null,
                        listOf(text("current", state.currentValue.name), text("target", state.targetValue.name), flag("animating", state.isAnimating))))
                    if (kind != NavigationSuiteType.None) points.add(box("navigation", nav))
                    if (bottom) points.add(box("primary", primary))
                    writer.submit(host.snapshot("frame-$t", "frame-$t", points))
                }
            }
        }
    }
}
