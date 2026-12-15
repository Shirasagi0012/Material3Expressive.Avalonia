@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.material3.adaptive.navigationsuite.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class NavigationSuiteConfig(val kind: String, val rtl: Boolean, val fixedInputs: Boolean = false)

@ParitySuite("navigation-suite")
class NavigationSuiteCases {
    @ParityScenario("container")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<NavigationSuiteConfig>()
        val initial = when(c.kind) {
            "ShortNavigationBarCompact" -> NavigationSuiteType.ShortNavigationBarCompact
            "ShortNavigationBarMedium" -> NavigationSuiteType.ShortNavigationBarMedium
            "WideNavigationRailCollapsed" -> NavigationSuiteType.WideNavigationRailCollapsed
            "WideNavigationRailExpanded" -> NavigationSuiteType.WideNavigationRailExpanded
            "NavigationBar" -> NavigationSuiteType.NavigationBar
            "NavigationRail" -> NavigationSuiteType.NavigationRail
            else -> NavigationSuiteType.NavigationDrawer
        }
        ComposeHost(writer,344,239).use { host ->
            val nav=Probe()
            val header=Probe()
            val icons=listOf(Probe(),Probe())
            var kind by mutableStateOf(initial)
            var arrangement by mutableStateOf<Arrangement.Vertical>(Arrangement.Top)
            var custom by mutableStateOf(false)
            host.mount {
                MaterialTheme(colorScheme=lightColorScheme(),motionScheme=MotionScheme.expressive()) {
                    CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                        Box(Modifier.fillMaxSize().background(Color.White)) {
                            val colors = if(custom) NavigationSuiteDefaults.colors(
                                shortNavigationBarContainerColor=Color(0xff7fffd4),
                                wideNavigationRailColors=WideNavigationRailDefaults.colors(containerColor=Color(0xfff5f5dc)),
                                navigationBarContainerColor=Color(0xffffc0cb), navigationRailContainerColor=Color(0xffdda0dd),
                                navigationDrawerContainerColor=Color(0xfffff8dc)) else NavigationSuiteDefaults.colors()
                            NavigationSuite(navigationSuiteType=kind, modifier=nav.modifier(), verticalArrangement=arrangement, colors=colors,
                                primaryActionContent={Box(header.modifier().size(43.dp,31.dp).background(Color.Red))}) {
                                repeat(2) { i ->
                                    NavigationSuiteItem(selected=i==0,onClick={},navigationSuiteType=kind,
                                        icon={Box(icons[i].modifier().size(20.dp).background(Color.Blue))},
                                        label={Box(Modifier.size(32.dp,12.dp).background(Color(0xff008000)))})
                                }
                            }
                        }
                    }
                }
            }
            for(i in 0..6) {
                when(i) { 1 -> arrangement=Arrangement.Center; 2 -> arrangement=Arrangement.Bottom
                    3 -> kind=NavigationSuiteType.None; 4 -> kind=initial; 5 -> custom=true; 6 -> custom=false }
                host.frame(i*16000L)
                val points=mutableListOf(ProbePoint("state","container",null,listOf(text("kind",kind.toString()))))
                listOf("nav" to nav,"header" to header,"first" to icons[0],"second" to icons[1]).forEach { (id,probe) ->
                    if(probe.coordinates?.isAttached==true) points.add(ProbePoint(id,id,null,probe.geometry().filter { it.name=="box" || it.name=="size" }))
                }
                writer.submit(host.snapshot("step-$i","step-$i",points))
            }
        }
    }
}
