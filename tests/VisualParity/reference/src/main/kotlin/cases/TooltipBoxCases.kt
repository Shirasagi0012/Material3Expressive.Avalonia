@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
@file:Suppress("DEPRECATION")
package parity
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.MutatorMutex
import androidx.compose.foundation.MutatePriority
import androidx.compose.foundation.shape.GenericShape
import androidx.compose.foundation.background
import androidx.compose.foundation.focusable
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.focus.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.input.key.*
import androidx.compose.ui.input.pointer.*
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.platform.LocalViewConfiguration
import androidx.compose.ui.platform.ViewConfiguration
import androidx.compose.ui.unit.*
import kotlinx.coroutines.*
import kotlinx.serialization.Serializable

@Serializable data class TooltipBoxConfig(val position:String="Above",val x:Int=112,val y:Int=80,val rtl:Boolean=false,
    val dark:Boolean=false,val spacing:Double=4.0,val contentWidth:Double=64.0,val contentHeight:Double=8.0,
    val action:String="none",val persistent:Boolean=false,val enabled:Boolean=true,val hasAction:Boolean=false,val elevation:Double=0.0,
    val anchorScale:Double=1.0,val rich:Boolean=false,val pointerKind:String="Touch",val longPressMilliseconds:Int=500,val caret:Boolean=false,val caretWidth:Double=16.0,val caretHeight:Double=8.0,val caretShape:String="none", val legacyPlacement:String?=null)
@ParitySuite("tooltip-box") class TooltipBoxCases {
    @ParityScenario("static") suspend fun static(writer:CaptureWriter)=capture(writer,false)
    @ParityScenario("dynamic") suspend fun dynamic(writer:CaptureWriter)=capture(writer,true)
    @ParityScenario("long-press") suspend fun longPress(writer:CaptureWriter)=capture(writer,true)
    internal suspend fun capture(writer:CaptureWriter,dynamic:Boolean) {
        val config=writer.readConfig<TooltipBoxConfig>()
        ComposeHost(writer,256,192).use {host ->
            val scene=Scene(config,dynamic)
            host.mount {scene.Content()};host.frame(-1000);host.frame(0)
            fun sample(id:String)=writer.submit(host.snapshot(id,id,scene.measure()))
            sample("initial");if(!dynamic)return
            var nextFrame=16000L
            fun advance(time:Long) {while(nextFrame<=time){host.frame(nextFrame);nextFrame+=16000};host.advanceTo(time)}
            fun change(time:Long,id:String,action:()->Unit){advance(time);action();writer.record(time,"mutation",id);host.draw();host.frame(time);sample(id)}
            fun times(vararg times:Long){times.forEach{advance(it);host.draw();sample("time-$it")}}
            fun show(){scene.scope.launch {scene.state.show(MutatePriority.UserInput)}}
            val center=checkNotNull(scene.anchor.coordinates).localToWindow(Offset(12f,12f)*ComposeHost.RenderScale.toFloat())/ComposeHost.RenderScale.toFloat()
            fun touch(down:Boolean) {
                host.scene.sendPointerEvent(if(down)PointerEventType.Press else PointerEventType.Release,
                    center*ComposeHost.RenderScale.toFloat(),timeMillis=1000+host.timeUs/1000,
                    type=if(config.pointerKind=="Pen")PointerType.Stylus else PointerType.Touch)
                host.scheduler.runCurrent()
            }
            when(config.action) {
                "long-press","short-press","long-press-disable" -> {
                    change(1000,"touch-down"){touch(true)}
                    if(config.action=="short-press") change(250000,"short-release"){touch(false)}
                    val shift=(config.longPressMilliseconds-500L)*1000
                    times(500000+shift,501000+shift,512000+shift,544000+shift,640000+shift,800000+shift)
                    if(config.action=="long-press") change(801000+shift,"touch-release"){touch(false)}
                    if(config.action=="long-press-disable") {
                        change(801000,"disable-input"){scene.enabled=false}
                        change(802000,"touch-release"){touch(false)}
                        change(803000,"application-default"){scene.scope.launch {
                            try {scene.state.show()} catch (_:CancellationException) {scene.applicationCancelled=true}
                        }}
                    }
                    times(816000+shift,960000+shift)
                }
                "timeout" -> {
                    change(1000,"show-default"){scene.scope.launch {
                        try {scene.state.show()} catch (_:CancellationException) {scene.applicationCancelled=true}
                    }}
                    times(16000,64000,400000,1500000,1501000,1520000,1584000,1904000)
                }
                "show" -> {change(1000,"show",::show);times(16000,32000,64000,112000,224000,400000);change(401000,"dismiss"){scene.state.dismiss()};times(416000,448000,512000,800000)}
                "interrupt" -> {change(1000,"show",::show);times(16000,32000,64000);change(65000,"dismiss"){scene.state.dismiss()};times(80000,96000);change(97000,"reopen",::show);times(112000,128000,224000,400000)}
                "hover" -> {change(1000,"enter"){host.input("move",center)};times(16000,64000,224000,400000);change(401000,"exit"){host.input("move",Offset(250f,185f))};times(416000,448000,512000,800000)}
                "hover-disable", "hover-disable-application" -> {
                    change(1000,"enter"){host.input("move",center)};times(16000,64000,224000,400000)
                    if(config.action=="hover-disable-application") change(401000,"application-show",::show)
                    change(402000,"disable-input"){scene.enabled=false};times(416000,448000,512000,800000)
                    change(801000,"enable-input"){scene.enabled=true}
                    change(802000,"exit"){host.input("move",Offset(250f,185f))}
                    change(803000,"reenter"){host.input("move",center)};times(816000,880000,1200000)
                }
                "focus","escape" -> {
                    change(1000,"focus"){scene.focus.requestFocus()};times(16000,64000,224000,400000)
                    if(config.hasAction) change(401000,"tab"){host.scene.sendKeyEvent(KeyEvent(Key.Tab,KeyEventType.KeyDown))}
                    else if(config.action=="escape") change(401000,"escape"){host.scene.sendKeyEvent(KeyEvent(Key.Escape,KeyEventType.KeyDown))}
                    else change(401000,"blur"){scene.outsideFocus.requestFocus()}
                    times(416000,448000,512000,800000)
                }
                "outside","request" -> {
                    val point=checkNotNull(scene.outside.coordinates).localToWindow(Offset(8f,8f)*ComposeHost.RenderScale.toFloat())/ComposeHost.RenderScale.toFloat()
                    change(1000,"down"){host.input("move",point);host.input("down",point)};change(2000,"up"){host.input("up",point)};times(16000,64000,224000,400000)
                }
                "resize" -> {
                    change(1000,"move"){scene.x=4;scene.y=4}
                    // Retain the first sample, then observe a further render turn
                    // without advancing the animation clock.
                    host.draw();sample("move-redraw")
                    change(2000,"grow"){scene.anchorWidth=40;scene.contentWidth=160.0};change(3000,"direction"){scene.position="End"}
                }
            }
        }
    }
    private class Scene(val config:TooltipBoxConfig,val dynamic:Boolean) {
        val state=TooltipState(initialIsVisible=!dynamic || config.action in setOf("outside","request","resize"),isPersistent=config.persistent,mutatorMutex=MutatorMutex())
        lateinit var scope:CoroutineScope
        val anchor=Probe();val tooltip=Probe();val content=Probe();val outside=Probe()
        val focus=FocusRequester();val outsideFocus=FocusRequester()
        var x by mutableStateOf(config.x);var y by mutableStateOf(config.y)
        var anchorWidth by mutableStateOf(24);var contentWidth by mutableStateOf(config.contentWidth)
        var position by mutableStateOf(config.position)
        var enabled by mutableStateOf(config.enabled)
        var requests=0;var presses=0;var painted=Color.Transparent;var applicationCancelled=false
        @Composable fun Content() {
            scope=rememberCoroutineScope()
            MaterialTheme(colorScheme=if(config.dark)darkColorScheme()else lightColorScheme(),motionScheme=MotionScheme.expressive()) {
                val platformViewConfiguration=LocalViewConfiguration.current
                CompositionLocalProvider(
                    LocalViewConfiguration provides object:ViewConfiguration by platformViewConfiguration {
                        override val longPressTimeoutMillis=config.longPressMilliseconds.toLong()
                    },
                    LocalLayoutDirection provides if(config.rtl)LayoutDirection.Rtl else LayoutDirection.Ltr) {
                    Box(Modifier.fillMaxSize().background(Color.White),contentAlignment=AbsoluteAlignment.TopLeft) {
                        val anchorPosition=when(position){"Above"->TooltipAnchorPosition.Above;"Below"->TooltipAnchorPosition.Below;"Left"->TooltipAnchorPosition.Left;"Right"->TooltipAnchorPosition.Right;"Start"->TooltipAnchorPosition.Start;"End"->TooltipAnchorPosition.End;else->error(position)}
                        Box(Modifier.absoluteOffset(x.dp,y.dp)) {
                        // AnchorScale is the anchor's own modifier, matching TooltipBox.RenderTransform.
                        // A graphicsLayer on the enclosing Box instead transforms the popup anchor's ancestor.
                        TooltipBox(modifier=Modifier.graphicsLayer(scaleX=config.anchorScale.toFloat(),scaleY=config.anchorScale.toFloat()),
                            positionProvider=when(config.legacyPlacement) {
                                "Plain" -> TooltipDefaults.rememberPlainTooltipPositionProvider(config.spacing.dp)
                                "Rich" -> TooltipDefaults.rememberRichTooltipPositionProvider(config.spacing.dp)
                                "Centered" -> TooltipDefaults.rememberTooltipPositionProvider(spacingBetweenTooltipAndAnchor = config.spacing.dp)
                                else -> TooltipDefaults.rememberTooltipPositionProvider(anchorPosition,config.spacing.toFloat().dp)
                            },state=state,
                            enableUserInput=dynamic&&enabled&&config.action !in setOf("outside","request","resize"),hasAction=config.hasAction,
                            onDismissRequest=if(config.action=="request")({requests++})else null,tooltip={
                                val body:@Composable ()->Unit={
                                    val color=LocalContentColor.current
                                    Canvas(content.modifier().size(contentWidth.toFloat().dp,config.contentHeight.toFloat().dp)){painted=color;drawRect(color)}
                                }
                                val caretShape=if(config.caretShape!="none") GenericShape { size,direction->
                                    val d=ComposeHost.RenderScale.toFloat()
                                    when(config.caretShape) {
                                        "cubic"->{moveTo(-12*d,0f);cubicTo(-12*d,5*d,-4*d,12*d,0f,12*d);cubicTo(4*d,12*d,12*d,5*d,12*d,0f);close()}
                                        "empty"->{}
                                        "arc"->{moveTo(-10*d,0f);arcTo(androidx.compose.ui.geometry.Rect(-10*d,-10*d,10*d,10*d),180f,-180f,false);close()}
                                        "hole"->{fillType=androidx.compose.ui.graphics.PathFillType.EvenOdd;moveTo(-14*d,0f);lineTo(0f,16*d);lineTo(14*d,0f);close();moveTo(-2*d,3*d);lineTo(2*d,3*d);lineTo(2*d,6*d);lineTo(-2*d,6*d);close()}
                                        "notch"->{moveTo(-12*d,0f);lineTo(-12*d,8*d);lineTo(0f,4*d);lineTo(12*d,8*d);lineTo(12*d,0f);close()}
                                        else->{moveTo(-size.width/4,0f);lineTo((if(direction==LayoutDirection.Rtl)-6 else 6)*d,12*d);lineTo(size.width/4,0f);close()}
                                    }
                                } else if(config.caret)TooltipDefaults.caretShape(DpSize(config.caretWidth.toFloat().dp,config.caretHeight.toFloat().dp))else null
                                if(config.rich) RichTooltip(modifier=tooltip.modifier(),caretShape=caretShape,shadowElevation=config.elevation.toFloat().dp,
                                    title={val color=LocalContentColor.current;Canvas(Modifier.size(32.dp,10.dp)){drawRect(color)}},
                                    action={val color=LocalContentColor.current;Canvas(Modifier.size(24.dp,12.dp)){drawRect(color)}},text=body)
                                else PlainTooltip(modifier=tooltip.modifier(),caretShape=caretShape,shadowElevation=config.elevation.toFloat().dp,content=body)
                            }) {Canvas(anchor.modifier().size(anchorWidth.dp,24.dp).focusRequester(focus).focusable(enabled=config.action !in setOf("long-press","short-press","long-press-disable"))){drawRect(Color.Blue)}}
                        }
                        Box(Modifier.absoluteOffset(16.dp,72.dp)) {
                        Canvas(outside.modifier().size(16.dp).focusRequester(outsideFocus).focusable()
                            .pointerInput(Unit) { awaitPointerEventScope { while(true) {
                                if(awaitPointerEvent(PointerEventPass.Initial).type==PointerEventType.Press) presses++
                            } } }){drawRect(Color.Red)}
                        }
                    }
                }
            }
        }
        fun measure():List<ProbePoint> {
            fun geometry(c:androidx.compose.ui.layout.LayoutCoordinates):List<Measurement> {
                val d=ComposeHost.RenderScale.toFloat()
                val corners=listOf(Offset.Zero,Offset(c.size.width.toFloat(),0f),Offset(c.size.width.toFloat(),c.size.height.toFloat()),Offset(0f,c.size.height.toFloat())).map{c.localToWindow(it)/d}
                val left=corners.minOf{it.x}.toDouble();val top=corners.minOf{it.y}.toDouble()
                return listOf(vector("box","rect",listOf(left,top,corners.maxOf{it.x}-left,corners.maxOf{it.y}-top),"dip","scene","geometry","layout.box.aabb.unclipped","LayoutCoordinates.size + localToWindow / density"),
                    vector("size","point",listOf(c.size.width.toDouble()/d,c.size.height.toDouble()/d),"dip","local","geometry","layout.box.local-size","LayoutCoordinates.size / density",listOf("width","height")))
            }
            val points=mutableListOf(ProbePoint("state","state",null,listOf(flag("visible",state.isVisible,definition="tooltip.state.is-visible"),flag("current",state.transition.currentState,definition="tooltip.transition.current-state"),
                flag("target",state.transition.targetState,definition="tooltip.transition.target-state"),number("requests",requests.toDouble(),"count",definition="tooltip.dismiss-request-count"),
                flag("applicationShowCancelled",applicationCancelled,definition="tooltip.application-show.cancelled"),
                number("presses",presses.toDouble(),"count",definition="tooltip.underlying-press-count"))),ProbePoint("anchor","anchor",null,geometry(checkNotNull(anchor.coordinates))))
            if(tooltip.coordinates?.isAttached==true) {
                // The outer TooltipBox content Box is outside its graphicsLayer Box.
                // Compare popup layout and local sizes, and use pixels for animated appearance.
                val c=checkNotNull(tooltip.coordinates)
                if(dynamic) points+=ProbePoint("popup","popup",null,geometry(checkNotNull(c.parentLayoutCoordinates?.parentLayoutCoordinates)))
                points+=ProbePoint("tooltip","tooltip",if(dynamic)"popup"else null,geometry(c).filter{!dynamic||it.name=="size"})
                val argb=painted.toArgb()
                points+=ProbePoint("content","content","tooltip",geometry(checkNotNull(content.coordinates)).filter{!dynamic||it.name=="size"}+vector("paint","color",listOf((argb ushr 16 and 255).toDouble(),(argb ushr 8 and 255).toDouble(),(argb and 255).toDouble(),(argb ushr 24).toDouble()),"srgba8","none","properties","tooltip.content.painted-solid-srgba8","Canvas inherited LocalContentColor.toArgb()"))
            }
            return points
        }
    }
}
