@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class)
package parity

import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.background
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CornerSize
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.focus.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Outline
import androidx.compose.ui.input.key.*
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.state.ToggleableState
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable
data class ToggleButtonConfig(val style:String="filled",val size:String="small",val checked:Boolean=false,
    val enabled:Boolean=true,val dark:Boolean=false,val rtl:Boolean=false,val icon:Boolean=false,val empty:Boolean=false,
    val width:Double?=null,val height:Double?=null,val custom:Boolean=false,val action:String="none",
    val stroke:Double?=null,val strokeOpacity:Double=1.0)

@ParitySuite("toggle-button")
class ToggleButtonCases {
    @ParityScenario("static")
    suspend fun static(writer:CaptureWriter) {
        val c=writer.readConfig<ToggleButtonConfig>()
        ComposeHost(writer,420,208).use { host ->
            val s=Scene(c); host.mount { s.Content() }; host.frame(-1000); host.frame(0)
            writer.submit(host.snapshot("initial","initial",s.measure()))
        }
    }
    @ParityScenario("behavior")
    suspend fun behavior(writer:CaptureWriter) {
        val c=writer.readConfig<ToggleButtonConfig>()
        ComposeHost(writer,420,208).use { host ->
            val s=Scene(c); host.mount { s.Content() }; host.frame(-1000); host.frame(0)
            val frameGrid = FrameGrid(host)
            fun sample(id:String)=writer.submit(host.snapshot(id,id,s.measure(),image=id!="time-32000"))
            fun times(vararg times:Long) { times.forEach { frameGrid.advanceTo(it); host.draw(); sample("time-$it") } }
            fun mutate(time:Long,id:String,change:()->Unit) { frameGrid.advanceTo(time); change(); writer.record(time,"mutation",id); host.draw(); sample(id) }
            fun input(time: Long, action: String, point: Offset, touch: Boolean = false) {
                frameGrid.advanceTo(time); host.input(action, point, touch); host.draw()
            }
            val coordinates=checkNotNull(s.button.coordinates)
            val center=coordinates.localToRoot(Offset(coordinates.size.width/2f,coordinates.size.height/2f))/ComposeHost.RenderScale.toFloat()
            val outside=Offset(415f,203f); sample("initial")
            when(c.action) {
                "resize", "before-overshoot" -> {
                    mutate(1000, "selected") { s.checked = true }
                    times(16000, 48000)
                    mutate(49000, "wide") { s.width = 96.0; s.height = 48.0 }
                    times(64000, 96000)
                    mutate(97000, "tall") { s.width = 72.0; s.height = 104.0 }
                    // The 7 dp target throws in CornerBasedShape.createOutline at the next frame.
                    times(112000, 128000)
                    if (c.action == "resize") times(144000, 160000, 400000)
                }
                "selection","reverse","third","shape" -> {
                    mutate(1000,"selected") { s.checked=true }; times(16000,32000,64000)
                    if(c.action=="reverse") mutate(65000,"reverse") { s.checked=false }
                    if(c.action=="third") { input(65000,"move",center); input(66000,"down",center); sample("third-target") }
                    if(c.action=="shape") mutate(65000,"shape-change") { s.customCheckedShape=true }
                    times(80000,160000,400000)
                    if(c.action=="third") { input(401000,"up",center); sample("release"); times(416000,800000) }
                }
                "theme" -> { mutate(1000,"dark") { s.dark=true }; times(16000,400000) }
                "space","enter" -> {
                    frameGrid.advanceTo(1000); s.requester.requestFocus(); host.scheduler.runCurrent(); host.draw(); sample("focus"); times(16000,80000)
                    val key=if(c.action=="space") Key.Spacebar else Key.Enter
                    frameGrid.advanceTo(81000); host.scene.sendKeyEvent(KeyEvent(key,KeyEventType.KeyDown)); host.scheduler.runCurrent(); host.draw(); sample("key-down"); times(96000,160000)
                    frameGrid.advanceTo(161000); host.scene.sendKeyEvent(KeyEvent(key,KeyEventType.KeyUp)); host.scheduler.runCurrent(); host.draw(); sample("key-up"); times(176000,400000)
                }
                "hover" -> { input(1000,"move",center); sample("hover"); times(16000,64000,160000); input(161000,"move",outside); sample("exit"); times(176000,400000) }
                else -> {
                    val touch = c.action == "touch" || c.action == "touch-after-mouse"
                    if (c.action == "touch-after-mouse") {
                        input(500, "down", outside); input(1000, "up", outside)
                    } else if (!touch && c.action != "first-press") {
                        input(1000, "move", if (c.action == "jump-press") outside else center)
                    }
                    input(2000, "down", center, touch); sample("press")
                    if(c.action=="quick" || c.action=="disabled-input") { input(5000,"up",center); sample("release"); times(16000,80000,240000,400000) }
                    else {
                        times(16000,32000,64000)
                        if(c.action=="cancel") input(65000,"move",outside)
                        if(c.action=="disable") mutate(65000,"disabled") { s.enabled=false }
                        times(80000,160000,240000); input(241000,"up",if(c.action=="cancel") outside else center, touch); sample("release"); times(256000,400000,800000)
                    }
                }
            }
        }
    }
    internal class Scene(val c:ToggleButtonConfig) {
        var checked by mutableStateOf(c.checked)
        var enabled by mutableStateOf(c.enabled)
        var dark by mutableStateOf(c.dark)
        var customCheckedShape by mutableStateOf(false)
        var width by mutableStateOf(c.width)
        var height by mutableStateOf(c.height)
        var interactions by mutableStateOf<MutableInteractionSource?>(null)
        var clicks=0
        val button=Probe(); val content=Probe(); val icon=Probe(); val requester=FocusRequester()
        @Composable fun Content() {
            MaterialTheme(colorScheme=if(dark) darkColorScheme() else lightColorScheme(),motionScheme=MotionScheme.expressive()) {
                CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    Box(Modifier.fillMaxSize().background(Color.White),contentAlignment=Alignment.Center) {
                        val size=when(c.size) { "xsmall"->ToggleButtonSize.ExtraSmall; "medium"->ToggleButtonSize.Medium; "large"->ToggleButtonSize.Large; "xlarge"->ToggleButtonSize.ExtraLarge; else->ToggleButtonSize.Small }
                        var modifier=button.modifier().focusRequester(requester)
                        width?.let { modifier = modifier.width(it.toFloat().dp) }
                        height?.let { modifier = modifier.height(it.toFloat().dp) }
                        val defaults = ToggleButtonDefaults.shapesFor(size)
                        val shapes = when {
                            c.action == "resize" || c.action == "before-overshoot" -> defaults.copy(
                                shape = RoundedCornerShape(CornerSize(152.dp), CornerSize(25), CornerSize(95.dp), CornerSize(3.dp)),
                                checkedShape = RoundedCornerShape(CornerSize(if (c.action == "resize") 24.dp else 7.dp), CornerSize(120.dp), CornerSize(11.dp), CornerSize(95))
                            )
                            customCheckedShape -> defaults.copy(checkedShape = RoundedCornerShape(18.dp))
                            else -> defaults
                        }
                        val colors=if(c.custom) ToggleButtonColors(Color(0xFF126E60),Color(0xFFF0E080),Color(0x70336699),Color(0x50556677),Color(0xFF335588),Color(0xFFFFEEDD))
                            else when(c.style) { "tonal"->FilledTonalToggleButtonDefaults.colors(); "elevated"->ElevatedToggleButtonDefaults.colors(); "outlined"->OutlinedToggleButtonDefaults.colors(); else->ToggleButtonDefaults.colors() }
                        val iconContent:(@Composable ()->Unit)?=if(c.icon) ({ Box(icon.modifier().fillMaxSize().background(LocalContentColor.current)) }) else null
                        val body:@Composable RowScope.()->Unit={ if(!c.empty) Box(content.modifier().size(32.dp,16.dp).background(LocalContentColor.current)) }
                        val change:(Boolean)->Unit={ clicks++; checked=it }
                        when(c.style) {
                            "tonal"->FilledTonalToggleButton(checked,change,modifier,buttonSize=size,enabled=enabled,icon=iconContent,shapes=shapes,colors=colors,interactionSource=interactions,content=body)
                            "elevated"->ElevatedToggleButton(checked,change,modifier,buttonSize=size,enabled=enabled,icon=iconContent,shapes=shapes,colors=colors,interactionSource=interactions,content=body)
                            "outlined"->OutlinedToggleButton(checked,change,modifier,buttonSize=size,enabled=enabled,icon=iconContent,shapes=shapes,colors=colors,interactionSource=interactions,content=body)
                            else->ToggleButton(checked,change,modifier,buttonSize=size,enabled=enabled,icon=iconContent,shapes=shapes,colors=colors,
                                border=c.stroke?.let { BorderStroke(it.toFloat().dp, Color.Red.copy(alpha=c.strokeOpacity.toFloat())) },
                                interactionSource=interactions,content=body)
                        }
                    }
                }
            }
        }
        fun measure():List<ProbePoint> {
            val root=checkNotNull(button.coordinates)
            val node=checkNotNull(field(root,"layoutNode"))
            val semantics=checkNotNull(cachedSemantics(node))
            val layers=mutableListOf<Pair<LayoutCoordinates,Any>>()
            var coordinator:Any?=root
            while(coordinator!=null) { field(coordinator,"layer")?.let { layers+=(coordinator as LayoutCoordinates) to it }; coordinator=field(coordinator,"wrapped") }
            val clipped=layers.single { (_,layer) -> ownedGraphicsLayer(layer).clip }
            val rr=(field(clipped.second,"outline") as Outline.Rounded).roundRect
            val corners=listOf(rr.topLeftCornerRadius.x,rr.topRightCornerRadius.x,rr.bottomRightCornerRadius.x,rr.bottomLeftCornerRadius.x).map { (it/ComposeHost.RenderScale).toDouble() }
            val elevation=layers.maxOf { (_,layer) -> ownedGraphicsLayer(layer).shadowElevation.toDouble()/ComposeHost.RenderScale }
            return listOf(ProbePoint("button","toggle-button",null,button.geometry().filter { it.name=="box" || it.name=="size" }+listOf(
                flag("checked",semantics[SemanticsProperties.ToggleableState]==ToggleableState.On,definition="toggle-button.checked"),flag("enabled",!semantics.contains(SemanticsProperties.Disabled),definition="toggle-button.enabled"),flag("focused",semantics.getOrElse(SemanticsProperties.Focused) { false },definition="button.focused"),number("clicks",clicks.toDouble(),"count",definition="toggle-button.click-count"))),
                ProbePoint("container","container","button",button.geometry(clipped.first).filter { it.name=="box" || it.name=="size" }+listOf(vector("corners","rect",corners,"dip","container","motion","toggle-button.visual-corner-radii",components=listOf("topLeft","topRight","bottomRight","bottomLeft")),number("shadowElevation",elevation,category="motion",definition="button.shadow-elevation"),buttonStateLayer(node))))+
                (if(c.empty) emptyList() else listOf(ProbePoint("content","content","container",content.geometry().filter { it.name=="box" || it.name=="size" })))+
                (if(c.icon) listOf(ProbePoint("icon","icon","container",icon.geometry().filter { it.name=="box" || it.name=="size" })) else emptyList())
        }
    }
}
