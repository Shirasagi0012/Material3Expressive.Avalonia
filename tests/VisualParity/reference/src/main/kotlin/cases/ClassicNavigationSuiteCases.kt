@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.material3.adaptive.navigationsuite.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*

@ParitySuite("classic-navigation-suite")
class ClassicNavigationSuiteCases {
    @ParityScenario("page")
    suspend fun capture(writer: CaptureWriter) {
        val config = writer.readConfig<NavigationSuiteConfig>()
        var kind by mutableStateOf(when (config.kind) {
            "ShortNavigationBarCompact" -> NavigationSuiteType.ShortNavigationBarCompact
            "ShortNavigationBarMedium" -> NavigationSuiteType.ShortNavigationBarMedium
            "WideNavigationRailCollapsed" -> NavigationSuiteType.WideNavigationRailCollapsed
            "WideNavigationRailExpanded" -> NavigationSuiteType.WideNavigationRailExpanded
            "NavigationBar" -> NavigationSuiteType.NavigationBar
            "NavigationRail" -> NavigationSuiteType.NavigationRail
            else -> NavigationSuiteType.NavigationDrawer
        })
        ComposeHost(writer, 371, 245).use { host ->
            val icon = Probe()
            val body = Probe()
            var clicks = 0
            var selected by mutableStateOf(false)
            var enabled by mutableStateOf(true)
            host.mount {
                MaterialTheme(colorScheme = lightColorScheme(), motionScheme = MotionScheme.expressive()) {
                    CompositionLocalProvider(
                        LocalLayoutDirection provides if (config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr,
                        LocalContentColor provides if (config.fixedInputs) Color(0xff008080) else LocalContentColor.current,
                    ) {
                        val beige = Color(0xfff5f5dc)
                        val green = Color(0xff008000)
                        val palette = NavigationSuiteDefaults.itemColors(
                            navigationBarItemColors = NavigationBarItemDefaults.colors(indicatorColor = Color.Yellow,
                                selectedIconColor = Color.Blue, unselectedIconColor = Color.Blue, disabledIconColor = Color.Blue,
                                selectedTextColor = green, unselectedTextColor = green, disabledTextColor = green),
                            navigationRailItemColors = NavigationRailItemDefaults.colors(indicatorColor = Color.Yellow,
                                selectedIconColor = Color.Blue, unselectedIconColor = Color.Blue, disabledIconColor = Color.Blue,
                                selectedTextColor = green, unselectedTextColor = green, disabledTextColor = green),
                            navigationDrawerItemColors = NavigationDrawerItemDefaults.colors(selectedContainerColor = Color.Yellow,
                                selectedIconColor = Color.Blue, unselectedIconColor = Color.Blue, selectedTextColor = green, unselectedTextColor = green))
                        NavigationSuiteScaffold(navigationSuiteItems = {
                            item(selected = selected, onClick = { clicks++; selected = !selected },
                                icon = { Box(icon.modifier().size(24.dp).background(Color.Blue)) },
                                label = { Box(Modifier.size(32.dp,16.dp).background(green)) },
                                alwaysShowLabel = false, enabled = enabled, colors = palette,
                                badge = { Box(Modifier.size(8.dp).background(Color.Red)) })
                            item(selected = false, onClick = {}, icon = { Box(Modifier.size(16.dp).background(Color.Red)) })
                        }, modifier = Modifier.fillMaxSize(), layoutType = kind, containerColor = Color.White,
                            navigationSuiteColors = NavigationSuiteDefaults.colors(shortNavigationBarContainerColor = beige,
                                wideNavigationRailColors = WideNavigationRailDefaults.colors(containerColor = beige),
                                navigationBarContainerColor = beige, navigationRailContainerColor = beige, navigationDrawerContainerColor = beige)) {
                            Box(Modifier.fillMaxSize().windowInsetsPadding(WindowInsets(4.dp,8.dp,10.dp,90.dp))) {
                                Box(body.modifier().fillMaxSize().background(Color(0xff008080)))
                            }
                        }
                    }
                }
            }
            for (t in 0L..880000L step 16000L) {
                host.advanceTo(t)
                if (t == 16000L || t == 448000L) {
                    val box = icon.coordinates!!
                    val p = box.localToRoot(Offset(box.size.width/2f, box.size.height/2f)) / ComposeHost.RenderScale.toFloat()
                    host.input("move", p)
                    host.input("down", p)
                    host.input("up", p)
                }
                if (t == 416000L) enabled = false
                if (t == 544000L) kind = NavigationSuiteType.NavigationBar
                if (t == 688000L) kind = NavigationSuiteType.None
                if (t == 752000L) kind = NavigationSuiteType.NavigationRail
                host.frame(t)
                if (t in listOf(0L,16000L,80000L,256000L,416000L,448000L,544000L,688000L,752000L,880000L)) {
                    val points = mutableListOf(ProbePoint("state","destination",null,
                        listOf(number("clicks",clicks.toDouble(),"count"), flag("selected",selected))))
                    listOf("body" to body, "icon" to icon).forEach { (id, probe) ->
                        if (probe.coordinates?.isAttached == true) points.add(ProbePoint(id,id,null,
                            probe.geometry().filter { it.name == "box" || it.name == "size" }))
                    }
                    writer.submit(host.snapshot("frame-$t","frame-$t",points))
                }
            }
        }
    }
}
