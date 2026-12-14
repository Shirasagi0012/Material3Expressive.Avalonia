@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class)
package parity

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.focusable
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.*
import androidx.compose.ui.input.key.*
import androidx.compose.ui.layout.findRootCoordinates
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.*
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch
import kotlinx.serialization.Serializable

@Serializable
data class ModalWideNavigationRailConfig(val hide:Boolean=false,val expanded:Boolean=false,val header:Boolean=false,
    val arrangement:String="top",val rtl:Boolean=false,val dark:Boolean=false,val insets:Boolean=false,val empty:Boolean=false,
    val customColors:Boolean=false,val customPadding:Boolean=false,val headerTopPadding:Double=0.0,val labelWidth:Double=32.0,
    val width:Double?=null,val action:String="none",val shape:String="default",val parentInsets:Boolean=false,
    val ownInsets:Boolean=false,val nestedInsets:Boolean=false,val observeInsets:Boolean=false,val ownPadding:Boolean=false)

@ParitySuite("modal-wide-navigation-rail")
class ModalWideNavigationRailCases {
    @ParityScenario("static")
    suspend fun static(writer:CaptureWriter) {
        val config=writer.readConfig<ModalWideNavigationRailConfig>()
        ComposeHost(writer,520,360).use { host ->
            val scene=Scene(config,host)
            host.mount { scene.Content() }; host.frame(-1000); host.frame(0)
            writer.submit(host.snapshot("initial","initial",scene.measure()))
        }
    }
    @ParityScenario("behavior")
    suspend fun behavior(writer:CaptureWriter) {
        val config=writer.readConfig<ModalWideNavigationRailConfig>()
        var bars by mutableStateOf(if (config.action == "window-insets") PlatformInsets(52, 28, 20, 44) else PlatformInsets.Zero)
        var keyboard by mutableStateOf(PlatformInsets.Zero)
        val context = object : PlatformContext by PlatformContext.Empty() {
            override val windowInsets = CaptureWindowInsets({ bars }, { keyboard })
        }
        ComposeHost(writer,520,360,context).use { host ->
            val scene=Scene(config,host)
            host.mount { scene.Content() }; host.frame(-1000); host.frame(0)
            fun sample(id:String)=writer.submit(host.snapshot(id,id,scene.measure()))
            val frameGrid = FrameGrid(host)
            fun times(vararg times:Long) { times.forEach { frameGrid.advanceTo(it); host.draw(); sample("time-$it") } }
            fun mutate(time:Long,id:String,action:()->Unit) { frameGrid.advanceTo(time); action(); writer.record(time,"mutation",id); host.draw(); host.frame(time); sample(id) }
            fun input(time:Long,action:String,point:Offset) { frameGrid.advanceTo(time); host.input(action,point); host.draw(); host.frame(time) }
            if(config.action.startsWith("escape")) {
                host.scene.sendKeyEvent(KeyEvent(Key.Tab,KeyEventType.KeyDown)); host.scene.sendKeyEvent(KeyEvent(Key.Tab,KeyEventType.KeyUp)); host.scheduler.runCurrent(); host.draw()
            }
            sample("initial")
            when(config.action) {
                "back-layout" -> {
                    val back = checkNotNull(scene.back)
                    mutate(1000, "same-edge") { back.update(.35f, !config.rtl) }
                    times(16000)
                    mutate(17000, "opposite-edge") { back.update(.35f, config.rtl) }
                    times(32000)
                    mutate(33000, "full") { back.update(1f, config.rtl) }
                    times(48000)
                    mutate(49000, "cancel") { back.cancel() }
                    times(64000, 80000, 112000, 160000, 400000)
                }
                "window-insets" -> {
                    mutate(1000, "keyboard") { keyboard = PlatformInsets(bottom = 320) }
                    times(16000)
                    mutate(17000, "new-bars") { bars = PlatformInsets(84, 56, 68, 76) }
                    times(32000)
                    mutate(33000, "hide") { keyboard = PlatformInsets.Zero }
                    times(48000)
                }
                "insets-change" -> {
                    mutate(1000,"changed-insets") { scene.changedInsets=true }; times(16000)
                    mutate(17000,"restored-insets") { scene.changedInsets=false }; times(32000)
                }
                "shape-change" -> {
                    mutate(1000,"rounded-shape") { scene.shape="round-percent" }; times(16000)
                    mutate(17000,"default-shape") { scene.shape="default" }; times(32000)
                }
                "reopen" -> {
                    mutate(1000,"first-open") { scene.scope.launch { scene.state.expand() } }
                    times(16000,32000,64000,400000,1200000)
                    mutate(1201000,"close") { scene.scope.launch { scene.state.collapse() } }
                    times(1232000,1264000,1600000,2400000)
                    mutate(2401000,"reopen") { scene.scope.launch { scene.state.expand() } }
                    times(2416000,2432000,2464000,2800000,3600000)
                }
                "rapid-reopen" -> {
                    mutate(1000,"open") { scene.scope.launch { scene.state.expand() } }
                    times(16000,32000)
                    mutate(33000,"close") { scene.scope.launch { scene.state.collapse() } }
                    times(48000,64000)
                    mutate(65000,"reopen") { scene.scope.launch { scene.state.expand() } }
                    times(80000,96000,160000,240000,400000,1200000)
                }
                "expand","collapse","reverse" -> {
                    mutate(1000,"expansion-change") { scene.scope.launch { scene.state.toggle() } }
                    times(16000,32000,64000,96000)
                    if(config.action=="reverse") mutate(97000,"expansion-reverse") { scene.scope.launch { scene.state.toggle() } }
                    times(160000,240000,400000,800000,1200000)
                }
                "theme" -> { mutate(1000,"dark-theme") { scene.dark=true }; times(16000,64000,160000,400000) }
                "escape","escape-no-back","escape-external" -> {
                    mutate(1000,"key-down") { host.scene.sendKeyEvent(KeyEvent(Key.Escape,KeyEventType.KeyDown)); host.scheduler.runCurrent() }
                    times(16000,64000)
                    mutate(65000,"key-up") { host.scene.sendKeyEvent(KeyEvent(Key.Escape,KeyEventType.KeyUp)); host.scheduler.runCurrent() }
                    times(80000,160000,400000,800000)
                }
                "scrim" -> {
                    input(1000,"move",Offset(500f,340f)); input(2000,"down",Offset(500f,340f)); sample("scrim-down")
                    input(5000,"up",Offset(500f,340f)); sample("scrim-up")
                    times(16000,64000,160000,400000,736000,752000,768000,784000,800000,816000,1200000)
                }
                else -> {
                    val direction=if(config.rtl) -1f else 1f
                    val origin=Offset(if(config.rtl) 410f else 110f,300f)
                    val distance=if(config.action=="drag-return") 60f else 160f
                    input(1000,"move",origin); input(2000,"down",origin); sample("drag-down")
                    input(18000,"move",origin+Offset(-40f*direction,0f)); sample("drag-start")
                    input(34000,"move",origin+Offset(-distance*direction,0f)); sample("drag-move")
                    if(config.action=="fling-return") input(50000,"move",origin+Offset(-120f*direction,0f))
                    val release=if(config.action.startsWith("fling")) 51000L else 90000L
                    val end=origin+Offset(-(if(config.action=="fling-return") 120f else distance)*direction,0f)
                    input(release,"up",end); sample("drag-up")
                    times(96000,160000,240000)
                    if (config.action=="drag-close") times(272000,288000,304000,320000,336000,352000,368000,384000)
                    times(400000,800000,1200000)
                }
            }
        }
    }
    private class Scene(val config:ModalWideNavigationRailConfig,val host:ComposeHost) {
        var dark by mutableStateOf(config.dark)
        var shape by mutableStateOf(config.shape)
        var changedInsets by mutableStateOf(false)
        lateinit var state:WideNavigationRailState
        lateinit var scope:CoroutineScope
        val page=Probe(); val item=Probe(); val icon=Probe(); val label=Probe()
        val painted=mutableMapOf<String,Color>()
        val back = if (config.action == "back-layout") WideRailBackLayout(config.rtl) else null
        var clicks=0
        @Composable fun Content() {
            MaterialTheme(colorScheme=if(dark) darkColorScheme() else lightColorScheme(),motionScheme=MotionScheme.expressive()) {
                CompositionLocalProvider(LocalLayoutDirection provides if(config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    val initial = if (config.expanded) WideNavigationRailValue.Expanded else WideNavigationRailValue.Collapsed
                    state = if (config.action == "escape-external") remember { ImmediateRailState(initial) }
                        else rememberWideNavigationRailState(initial)
                    scope=rememberCoroutineScope()
                    Row(Modifier.fillMaxSize().background(Color.White).padding(16.dp).then(if(config.parentInsets)Modifier.consumeWindowInsets(if(changedInsets)WindowInsets(60.dp,60.dp,60.dp,60.dp) else WindowInsets(40.dp,40.dp,40.dp,40.dp)) else Modifier)) {
                        var modifier:Modifier=Modifier
                        if(changedInsets || config.ownPadding)modifier=modifier.consumeWindowInsets(if(changedInsets) PaddingValues(start=18.dp,top=4.dp,end=2.dp,bottom=3.dp) else PaddingValues(start=3.dp,top=2.dp,end=9.dp,bottom=1.dp))
                        if(config.ownInsets)modifier=modifier.consumeWindowInsets(WindowInsets(30.dp,30.dp,30.dp,30.dp))
                        if(config.width!=null) modifier=modifier.width(config.width.toFloat().dp)
                        if (back != null) {
                            back.Mount(state, { Box { Marker(null,48.0,40.0,false,null) } }, { Items() })
                        } else ModalWideNavigationRail(modifier=modifier,state=state,hideOnCollapse=config.hide,
                            header=if(config.header) ({ Marker(null,48.0,40.0,false,null) }) else null,
                            expandedHeaderTopPadding=config.headerTopPadding.toFloat().dp,
                            arrangement=arrange(config.arrangement),
                            windowInsets=if(changedInsets)WindowInsets(36.dp,34.dp,32.dp,38.dp) else if(config.insets) WindowInsets(left=13.dp,top=7.dp,right=5.dp,bottom=11.dp) else WideNavigationRailDefaults.windowInsets,
                            contentPadding=if(config.customPadding) PaddingValues(start=7.dp,top=13.dp,end=11.dp,bottom=5.dp) else WideNavigationRailDefaults.ContentPadding,
                            expandedProperties=ModalWideNavigationRailProperties(shouldDismissOnBackPress=config.action!="escape-no-back"),
                            colors=if(config.customColors) WideNavigationRailDefaults.colors(containerColor=Color(0xFFE0F0E8),contentColor=Color(0xFF126E60),
                                modalContainerColor=Color(0xFFD6E8F6),modalContentColor=Color(0xFF246893),modalScrimColor=Color(0x66365A80)) else WideNavigationRailDefaults.colors(),
                            collapsedShape=resolveSheetShape(shape) ?: if(config.customColors) RoundedCornerShape(8.dp) else WideNavigationRailDefaults.modalCollapsedShape,
                            expandedShape=resolveSheetShape(shape) ?: if(config.customColors) RoundedCornerShape(28.dp) else WideNavigationRailDefaults.modalExpandedShape) {
                            Items()
                        }
                        Canvas(page.modifier().weight(1f).fillMaxHeight()) { drawRect(Color(0xFFF0F0F0)) }
                    }
                }
            }
        }
        @Composable private fun Items() {
            if(!config.empty) {
                WideNavigationRailItem(true,{clicks++},icon={
                    if(config.nestedInsets)Box(Modifier.windowInsetsPadding(WindowInsets(left=13.dp,top=7.dp,right=5.dp,bottom=11.dp))){Marker(icon,24.0,24.0,true,"icon")}
                    else Marker(icon,24.0,24.0,true,"icon")
                },
                    label={Marker(label,config.labelWidth,16.0,false,"label")},railExpanded=state.targetValue==WideNavigationRailValue.Expanded,modifier=item.modifier())
                WideNavigationRailItem(false,{},icon={Marker(null,24.0,24.0,true,null)},label={Marker(null,48.0,16.0,false,null)},railExpanded=state.targetValue==WideNavigationRailValue.Expanded)
                WideNavigationRailItem(false,{},icon={Marker(null,24.0,24.0,true,null)},label=null,railExpanded=state.targetValue==WideNavigationRailValue.Expanded)
            }
        }

        private var consumedInsets=List(4){0.0}
        @Composable fun Marker(probe:Probe?,width:Double,height:Double,isIcon:Boolean,id:String?) {
            val color=LocalContentColor.current
            val density=androidx.compose.ui.platform.LocalDensity.current
            val direction=LocalLayoutDirection.current
            if(id!=null) painted[id]=color
            val focus=if(height==40.0 && config.action.startsWith("escape")) Modifier.focusable() else Modifier
            val consumption=if(config.observeInsets && id=="icon")Modifier.onConsumedWindowInsetsChanged { insets ->
                consumedInsets=listOf(insets.getLeft(density,direction),insets.getTop(density),insets.getRight(density,direction),insets.getBottom(density)).map{it.toDouble()/ComposeHost.RenderScale}
            } else Modifier
            Canvas((probe?.modifier() ?: Modifier).then(focus).then(consumption).size(width.toFloat().dp,height.toFloat().dp)) {
                if(isIcon) {
                    drawRect(color,size=Size(size.width/3,size.height))
                    drawRect(color,topLeft=Offset(size.width/3,0f),size=Size(size.width*2/3,size.height/3))
                } else drawRect(color)
            }
        }
        fun measure():List<ProbePoint> {
            fun geometry(probe:Probe):List<Measurement> {
                // A scaled scene box needs all four transformed corners.
                if (back != null) return probe.geometry().filter { it.name=="box" || it.name=="size" }
                val c=checkNotNull(probe.coordinates)
                val root=c.findRootCoordinates()
                // NodeCoordinator.localToRoot uses RectManager's cached offsets.
                // During minimum-size coercion they can lag the drawn placement.
                // Walk the public coordinate chain instead, without cached rects.
                val origin=root.localPositionOf(c,Offset.Zero)/ComposeHost.RenderScale.toFloat()
                return listOf(vector("box","rect",listOf(origin.x.toDouble(),origin.y.toDouble(),c.size.width.toDouble()/ComposeHost.RenderScale,c.size.height.toDouble()/ComposeHost.RenderScale),
                    "dip","scene","geometry","layout.box.aabb.unclipped","derived: LayoutCoordinates.size + root.localPositionOf / density"),
                    vector("size","point",listOf(c.size.width.toDouble()/ComposeHost.RenderScale,c.size.height.toDouble()/ComposeHost.RenderScale),
                    "dip","local","geometry","layout.box.local-size","derived: LayoutCoordinates.size / density",listOf("width","height")))
            }
            val points=mutableListOf(ProbePoint("page","page",null,geometry(page)+listOf(
                text("targetValue",state.targetValue.name,definition="wide-navigation-rail.state.target-value"),
                text("currentValue",state.currentValue.name,definition="wide-navigation-rail.state.current-value"),
                flag("isAnimating",state.isAnimating,definition="wide-navigation-rail.state.is-animating"))))
            if(config.empty || item.coordinates?.isAttached!=true) return points
            points+=ProbePoint("item","navigation-item",null,geometry(item)+number("clicks",clicks.toDouble(),"count",definition="navigation-item.click-callback-count"))
            fun marker(id:String,probe:Probe) {
                val argb=checkNotNull(painted[id]).toArgb()
                points+=ProbePoint(id,id,"item",geometry(probe)+vector("color","color",listOf((argb ushr 16 and 255).toDouble(),(argb ushr 8 and 255).toDouble(),(argb and 255).toDouble(),(argb ushr 24).toDouble()),
                    "srgba8","none","properties","navigation-item.content-inherited-srgba8","Canvas consumed LocalContentColor.toArgb()"))
            }
            marker("icon",icon); marker("label",label)
            if(config.observeInsets)points+=ProbePoint("consumption","consumption","item",listOf(vector("insets","rect",consumedInsets,
                "dip","physical","properties","window-insets.consumed","onConsumedWindowInsetsChanged",listOf("left","top","right","bottom"))))
            return points
        }
    }
    companion object {
        private fun arrange(value:String):Arrangement.Vertical=when(value) {
            "custom-inset"->CustomRailArrangement(false); "custom-reverse"->CustomRailArrangement(true);
            "center"->Arrangement.Center; "bottom"->Arrangement.Bottom; "space-between"->Arrangement.SpaceBetween;
            "space-around"->Arrangement.SpaceAround; "space-evenly"->Arrangement.SpaceEvenly;
            "spaced-center"->Arrangement.spacedBy(8.dp,Alignment.CenterVertically); else->Arrangement.Top
        }
    }
}
