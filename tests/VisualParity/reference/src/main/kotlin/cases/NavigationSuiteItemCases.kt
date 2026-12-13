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
import kotlinx.serialization.Serializable

@Serializable data class NavigationSuiteItemConfig(val kind: String, val rtl: Boolean, val custom: Boolean, val fixedInputs: Boolean = false)

@ParitySuite("navigation-suite-item")
class NavigationSuiteItemCases {
    @ParityScenario("destination")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<NavigationSuiteItemConfig>()
        var kind by mutableStateOf(when(c.kind) {
            "ShortNavigationBarCompact" -> NavigationSuiteType.ShortNavigationBarCompact
            "ShortNavigationBarMedium" -> NavigationSuiteType.ShortNavigationBarMedium
            "WideNavigationRailCollapsed" -> NavigationSuiteType.WideNavigationRailCollapsed
            "WideNavigationRailExpanded" -> NavigationSuiteType.WideNavigationRailExpanded
            "NavigationBar" -> NavigationSuiteType.NavigationBar
            "NavigationRail" -> NavigationSuiteType.NavigationRail
            else -> NavigationSuiteType.NavigationDrawer
        })
        ComposeHost(writer,256,128).use { host ->
            var selected by mutableStateOf(false)
            var enabled by mutableStateOf(true)
            var showBadge by mutableStateOf(true)
            var clicks = 0
            val icon = Probe()
            val label = Probe()
            val badge = Probe()
            host.mount {
                MaterialTheme(colorScheme=lightColorScheme(),motionScheme=MotionScheme.expressive()) {
                    CompositionLocalProvider(
                        LocalLayoutDirection provides if(c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr,
                        LocalContentColor provides if(c.fixedInputs) Color(0xff008080) else LocalContentColor.current,
                    ) {
                        Box(Modifier.fillMaxSize().background(Color.White)) {
                            NavigationSuiteItem(selected=selected,onClick={clicks++;selected=!selected},
                                icon={Box(icon.modifier().size(24.dp).background(Color.Blue))},
                                label={Box(label.modifier().size(32.dp,16.dp).background(Color(0xff008000)))},
                                badge=if(showBadge) ({Box(badge.modifier().size(10.dp,8.dp).background(Color.Red))}) else null,
                                modifier=Modifier.width(180.dp),navigationSuiteType=kind,enabled=enabled,
                                colors=if(c.custom) ShortNavigationBarItemDefaults.colors(selectedIconColor=Color.Blue,
                                    selectedTextColorTopIconPosition=Color.Red,selectedTextColorStartIconPosition=Color(0xff008000),
                                    selectedIndicatorColor=Color.Yellow,unselectedIconColor=Color.Black,unselectedTextColor=Color.Gray,
                                    disabledIconColor=Color.Magenta,disabledTextColor=Color.Cyan) else null)
                        }
                    }
                }
            }
            for(t in 0L..1120000L step 16000L) {
                host.advanceTo(t)
                if(t == 16000L || t == 480000L) {
                    val box=icon.coordinates!!
                    val p=box.localToRoot(Offset(box.size.width/2f,box.size.height/2f)) / ComposeHost.RenderScale.toFloat()
                    host.input("move",p);host.input("down",p);host.input("up",p)
                }
                if(t==400000L) enabled=false
                if(t==560000L) showBadge=false
                if(t==640000L) {enabled=true;kind=NavigationSuiteType.ShortNavigationBarMedium}
                if(t==1056000L) kind=NavigationSuiteType.None
                host.frame(t)
                if(t in listOf(0L,16000L,64000L,256000L,400000L,480000L,560000L,640000L,800000L,1024000L,1120000L)) {
                    val points=mutableListOf(ProbePoint("state","destination",null,listOf(number("clicks",clicks.toDouble(),"count"),flag("selected",selected))))
                    listOf("icon" to icon,"label" to label,"badge" to badge).forEach { (id,probe) ->
                        if(probe.coordinates?.isAttached==true) points.add(ProbePoint(id,id,null,probe.geometry().filter { it.name=="box" || it.name=="size" }))
                    }
                    writer.submit(host.snapshot("frame-$t","frame-$t",points))
                }
            }
        }
    }
}
