@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.material3.adaptive.navigationsuite.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.*
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch
import kotlinx.serialization.Serializable

@Serializable data class NavigationSuitePageConfig(val rtl: Boolean, val rail: Boolean, val window: Boolean = false)

@ParitySuite("navigation-suite-scaffold")
class NavigationSuiteScaffoldCases {
    @ParityScenario("page")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<NavigationSuitePageConfig>()
        val platform = object : PlatformContext by PlatformContext.Empty() {
            override val windowInsets = CaptureWindowInsets({
                if (c.window) PlatformInsets(52, 28, 20, 44) else PlatformInsets.Zero
            })
        }
        ComposeHost(writer,337,247,platform).use { host ->
            val body = Probe()
            val action = Probe()
            val icon = Probe()
            lateinit var state: NavigationSuiteScaffoldState
            lateinit var scope: CoroutineScope
            var kind by mutableStateOf(if(c.rail) NavigationSuiteType.NavigationRail else NavigationSuiteType.ShortNavigationBarCompact)
            host.mount {
                state = rememberNavigationSuiteScaffoldState()
                scope = rememberCoroutineScope()
                MaterialTheme(colorScheme=lightColorScheme(), motionScheme=MotionScheme.expressive()) {
                    CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                        NavigationSuiteScaffold(navigationItems = {
                            NavigationSuiteItem(selected=false,onClick={},navigationSuiteType=kind, label=null,
                                icon={Box(icon.modifier().size(20.dp).background(Color.Blue))})
                        }, modifier=Modifier.fillMaxSize(), navigationSuiteType=kind, state=state,
                            navigationSuiteColors=NavigationSuiteDefaults.colors(shortNavigationBarContainerColor=Color(0xfff5f5dc),
                                navigationRailContainerColor=Color(0xffdda0dd),navigationBarContainerColor=Color(0xffffc0cb)),
                            containerColor=Color.White, primaryActionContent={Box(action.modifier().size(30.dp,19.dp).background(Color.Red))}) {
                            Box(Modifier.fillMaxSize().windowInsetsPadding(WindowInsets(10.dp,9.dp,15.dp,90.dp))) {
                                Box(body.modifier().fillMaxSize().background(Color(0xff008000)))
                            }
                        }
                    }
                }
            }
            fun box(id: String, probe: Probe) = ProbePoint(id,id,null,probe.geometry().filter { it.name=="box" || it.name=="size" })
            for(t in 0L..1408000L step 16000L) {
                host.advanceTo(t)
                if(t==16000L) scope.launch { state.hide() }
                if(t==624000L) kind=if(c.rail) NavigationSuiteType.NavigationBar else NavigationSuiteType.NavigationRail
                if(t==640000L) scope.launch { state.show() }
                if(t==1376000L) kind=NavigationSuiteType.None
                host.frame(t)
                if(t in listOf(0L,32000L,128000L,512000L,624000L,640000L,800000L,1024000L,1344000L,1408000L)) {
                    val points=mutableListOf(box("body",body), ProbePoint("state","page",null,
                        listOf(text("current",state.currentValue.name),flag("animating",state.isAnimating))))
                    if(kind!=NavigationSuiteType.None) { points.add(box("action",action)); points.add(box("icon",icon)) }
                    writer.submit(host.snapshot("frame-$t","frame-$t",points))
                }
            }
        }
    }
}
