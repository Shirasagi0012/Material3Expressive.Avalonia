@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
@file:Suppress("INVISIBLE_MEMBER", "INVISIBLE_REFERENCE")
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.interaction.*
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.PlatformContext
import androidx.compose.ui.platform.ViewConfiguration
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class NativeSliderSourceConfig(val vertical:Boolean=false,val action:String="overlap",val loose:Boolean=false,val reassign:Boolean=false)

@ParitySuite("native-slider-source")
class NativeSliderSourceCases {
    @ParityScenario("feedback") suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<NativeSliderSourceConfig>();val slider=Probe();val label=Probe()
        var source by mutableStateOf(MutableInteractionSource());var enabled by mutableStateOf(true)
        val thickness=if(c.loose)80.dp else 48.dp
        val state=SliderState(.25f)
        // ComposeSceneMediator.desktop.kt supplies 18 dp in pixels. PlatformContext.Empty
        // fixes the slop at 18 px, which changes the first drag delta at 4x.
        val empty=PlatformContext.Empty()
        val desktop=object:PlatformContext by empty {
            override val viewConfiguration=object:ViewConfiguration by empty.viewConfiguration {
                override val touchSlop=18f*ComposeHost.RenderScale
            }
        }
        ComposeHost(writer,360,360,desktop).use { host ->
            host.mount {
                MaterialTheme(colorScheme=lightColorScheme(),motionScheme=MotionScheme.expressive()) {
                    CompositionLocalProvider(LocalRippleThemeConfiguration provides RippleDefaults.InsetFocusRingThemeConfiguration) {
                        Box(Modifier.fillMaxSize().background(Color.White),contentAlignment=Alignment.Center) {
                            Label(interactionSource=source,label={Box(label.modifier().size(40.dp,24.dp).background(Color.Blue))}) {
                                if(c.vertical) VerticalSlider(state=state,onValueChange={state.value=it},modifier=slider.modifier().size(thickness,240.dp),topToBottom=false,enabled=enabled,interactionSource=source)
                                else Slider(state=state,onValueChange={state.value=it},modifier=slider.modifier().size(240.dp,thickness),enabled=enabled,interactionSource=source)
                            }
                        }
                    }
                }
            };host.frame(-1000);host.frame(0)
            val frameGrid = FrameGrid(host)
            fun sample(id:String)=writer.submit(host.snapshot(id,id,listOf(ProbePoint("slider","slider",null,
                slider.geometry().filter{it.name in listOf("box","size")}+listOf(
                    number("value",state.value.toDouble(),definition="slider.actual-value"),
                    number("thumbExtent",(if(c.vertical)state.thumbHeight else state.thumbWidth).toDouble(),"px",definition="slider.track-thumb-extent"),
                    flag("label",label.coordinates?.isAttached==true,definition="label.popup.attached"))))))
            fun change(at:Long,id:String,action:()->Unit){frameGrid.advanceTo(at);action();host.draw();host.frame(at);sample(id)}
            val press=PressInteraction.Press(Offset.Zero);val drag=DragInteraction.Start();val focus=FocusInteraction.Focus();val old=source
            val point=if(c.vertical)Offset(180f,239f)else Offset(121f,180f)
            val afterHover=c.action=="pointer-after-hover"
            sample("initial")
            if(afterHover) change(1000,"hover"){host.input("move",point)}
            change(if(afterHover) 9000L else 1000L,"start"){
                when(c.action){
                    "focus"->source.tryEmit(focus)
                    "pointer"->{host.input("move",point);host.input("down",point)}
                    "pointer-after-hover"->host.input("down",point)
                    else->source.tryEmit(press)
                }
            }
            listOf(16000L,64000L,160000L).forEach{frameGrid.advanceTo(it);sample("time-$it")}
            change(161000,"change"){
                when(c.action){
                    "focus"->source.tryEmit(FocusInteraction.Unfocus(focus))
                    "cancel"->{source.tryEmit(PressInteraction.Cancel(press));source.tryEmit(drag)}
                    "replace"->source=MutableInteractionSource()
                    "disable"->enabled=false
                    "pointer","pointer-after-hover"->host.input("move",point+if(c.vertical)Offset(0f,-24f)else Offset(24f,0f))
                    else->{source.tryEmit(drag);source.tryEmit(PressInteraction.Release(press))}
                }
            }
            listOf(176000L,240000L,320000L).forEach{frameGrid.advanceTo(it);sample("time-$it")}
            change(321000,"end"){
                when(c.action){
                    "pointer","pointer-after-hover"->{host.input("up",point+if(c.vertical)Offset(0f,-24f)else Offset(24f,0f));host.input("move",Offset(5f,5f))}
                    "cancel"->source.tryEmit(DragInteraction.Cancel(drag))
                    "replace"->{old.tryEmit(PressInteraction.Release(press));source.tryEmit(drag)}
                    else->{source.tryEmit(PressInteraction.Release(press));source.tryEmit(DragInteraction.Stop(drag))}
                }
            }
            if(c.reassign) change(322000,"reset"){state.value=.375f}
            listOf(336000L,400000L,640000L).forEach{frameGrid.advanceTo(it);sample("time-$it")}
        }
    }
}
