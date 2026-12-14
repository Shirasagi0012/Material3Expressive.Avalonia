@file:OptIn(androidx.compose.material3.ExperimentalMaterial3ExpressiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
@file:Suppress("INVISIBLE_MEMBER", "INVISIBLE_REFERENCE")
package parity

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.AbsoluteAlignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.*
import androidx.compose.ui.navigationevent.BackNavigationEventInput
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.*
import androidx.navigationevent.NavigationEventDispatcher
import kotlinx.serialization.Serializable

@Serializable data class NativeMenuMotionConfig(val baseline:Boolean=false,val rtl:Boolean=false,val action:String="show")

@ParitySuite("native-menu-motion")
class NativeMenuMotionCases {
    @ParityScenario("behavior")
    suspend fun behavior(writer:CaptureWriter) {
        val config=writer.readConfig<NativeMenuMotionConfig>()
        ComposeHost(writer,320,240).use { host ->
            var expanded by mutableStateOf(false)
            var attached by mutableStateOf(true)
            var anchorIndex by mutableStateOf(0)
            var calls=0
            val marker=Probe()
            val other=Probe()
            val grouped=config.action=="group-hover"
            val backInput = if (config.action == "desktop-escape") BackNavigationEventInput() else null
            val backOwner = backInput?.let { input ->
                provideBackDispatcher(NavigationEventDispatcher().also { it.addInput(input) })
            }
            host.mount {
                MaterialTheme(colorScheme=lightColorScheme(),motionScheme=MotionScheme.expressive()) {
                    val direction = LocalLayoutDirection provides if(config.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr
                    CompositionLocalProvider(*listOfNotNull(direction, backOwner).toTypedArray()) {
                        Box(Modifier.fillMaxSize().background(Color.White),contentAlignment=AbsoluteAlignment.TopLeft) {
                            if(attached) key(anchorIndex) {
                                val x=if(anchorIndex==1)48 else if(config.action=="edge")292 else 112
                                val y=if(anchorIndex==1)120 else if(config.action=="edge")208 else if(grouped)48 else 64
                                Box(Modifier.absoluteOffset(x.dp,y.dp).size(24.dp).background(Color.Blue)) {
                                    val label:@Composable ()->Unit={val color=LocalContentColor.current;Canvas(marker.modifier().size(48.dp,16.dp)){drawRect(color)}}
                                    val click:()->Unit={calls++;expanded=false}
                                    if(config.baseline) DropdownMenu(expanded=expanded,onDismissRequest={expanded=false},shadowElevation=0.dp) {
                                        DropdownMenuItem(text=label,onClick=click)
                                    } else DropdownMenuPopup(expanded=expanded,onDismissRequest={expanded=false}) {
                                        if (grouped) {
                                            listOf(marker, other).forEachIndexed { i, probe ->
                                                if (i > 0) Spacer(Modifier.height(MenuDefaults.GroupSpacing))
                                                DropdownMenuGroup(shapes=MenuDefaults.groupShape(i,2),shadowElevation=0.dp) {
                                                    SelectableDropdownMenuItem(selected=false, onClick=click, shapes=MenuDefaults.itemShape(0,1),
                                                        text={
                                                            val color=LocalContentColor.current
                                                            Canvas(probe.modifier().size(48.dp,16.dp)) { drawRect(color) }
                                                        })
                                                }
                                            }
                                        } else DropdownMenuGroup(shapes=MenuDefaults.groupShapes(),shadowElevation=0.dp) {
                                            SelectableDropdownMenuItem(selected=false,text=label,onClick=click,shapes=MenuDefaults.itemShapes())
                                        }
                                    }
                                }
                            }
                            if(anchorIndex==1) Box(Modifier.absoluteOffset(112.dp,64.dp).size(24.dp).background(Color.Blue))
                        }
                    }
                }
            }
            host.frame(-1000);host.frame(0)
            fun appearance():Pair<Float,Float> {
                var parent=marker.coordinates
                while(parent!=null) {
                    var coordinator:Any?=parent
                    while(coordinator!=null) {
                        val layer=field(coordinator,"layer")
                        if(layer!=null) {
                            val graphics=checkNotNull(field(layer,"graphicsLayer"))
                            fun value(name:String)=graphics.javaClass.methods.single{it.name==name&&it.parameterCount==0}.invoke(graphics) as Float
                            val scale=value("getScaleX");val alpha=value("getAlpha")
                            if(scale!=1f || alpha!=1f)return scale to alpha
                        }
                        coordinator=field(coordinator,"wrappedBy")
                    }
                    parent=parent.parentLayoutCoordinates
                }
                return 1f to 1f
            }
            fun sample(id:String) {
                val visible=marker.coordinates?.isAttached==true
                val points=mutableListOf(ProbePoint("state","state",null,listOf(
                    flag("expanded",expanded,definition="dropdown.expanded"),flag("presented",visible,definition="dropdown.content-presented"),
                    number("activations",calls.toDouble(),"count",definition="menu.activations"))))
                if(visible) {
                    points+=ProbePoint("content","content",null,marker.geometry().filter{it.name=="box"||it.name=="size"})
                    if (grouped) points+=ProbePoint("second","content",null,other.geometry().filter{it.name=="box"||it.name=="size"})
                    val(scale,alpha)=appearance()
                    points+=ProbePoint("appearance","popup",null,listOf(number("scale",scale.toDouble(),"none",category="motion",definition="dropdown.appearance.scale"),
                        number("alpha",alpha.toDouble(),"none",category="motion",definition="dropdown.appearance.alpha")))
                }
                writer.submit(host.snapshot(id,id,points))
            }
            val frameGrid = FrameGrid(host)
            fun change(time:Long,id:String,action:()->Unit){frameGrid.advanceTo(time);action();writer.record(time,"mutation",id);host.scheduler.runCurrent();host.draw()}
            fun at(vararg times:Long){times.forEach{frameGrid.advanceTo(it);host.draw();sample("time-$it")}}
            sample("initial")
            change(1000,"open"){expanded=true};at(16000,32000,64000)
            if (grouped) {
                fun hover(probe:Probe) {
                    val c=checkNotNull(probe.coordinates)
                    host.input("move", c.localToWindow(Offset(c.size.width/2f,c.size.height/2f))/ComposeHost.RenderScale.toFloat())
                }
                at(160000,800000)
                change(801000,"first"){hover(marker)}; at(1088000)
                change(1089000,"second"){hover(other)}; at(1104000,1152000,1248000,1648000)
                change(1649000,"return"){hover(marker)}; at(1712000,2208000)
            } else if(config.action=="reverse") {
                change(65000,"close"){expanded=false};at(80000,96000)
                change(97000,"reopen"){expanded=true};at(112000,160000,400000,800000)
            } else {
                at(160000,400000,800000)
                change(801000,config.action) {
                    when(config.action) {
                        "command"->{
                            val c=checkNotNull(marker.coordinates)
                            val point=c.localToWindow(Offset(c.size.width/2f,c.size.height/2f))/ComposeHost.RenderScale.toFloat()
                            host.input("move",point);host.input("down",point);host.input("up",point)
                        }
                        "escape", "desktop-escape" -> for (type in listOf(KeyEventType.KeyDown, KeyEventType.KeyUp)) {
                            val event = KeyEvent(Key.Escape, type)
                            // ComposeSceneMediator.desktop.kt gives unhandled keys to the window back input.
                            if (!host.scene.sendKeyEvent(event)) backInput?.onKeyEvent(event)
                        }
                        "outside"->{host.input("move",Offset(8f,8f));host.input("down",Offset(8f,8f));host.input("up",Offset(8f,8f))}
                        "unload"->attached=false
                        "new-anchor"->anchorIndex=1
                        else->expanded=false
                    }
                }
                at(816000,832000,864000,960000,1200000)
            }
        }
    }
}
