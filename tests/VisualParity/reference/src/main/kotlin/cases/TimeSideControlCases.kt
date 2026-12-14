@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.*
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.platform.LocalCursorBlinkEnabled
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.SemanticsConfiguration
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put

@Serializable data class TimeSideControlConfig(val kind:String="input",val clock24:Boolean=false,
    val rtl:Boolean=false,val dark:Boolean=false,val templateOnly:Boolean=false,val action:String="none",
    val toggleWidth:Int=24)

@ParitySuite("time-picker-side-control")
class TimeSideControlCases {
    @ParityScenario("side-control") suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<TimeSideControlConfig>()
        var state by mutableStateOf(TimePickerState(2,30,c.clock24))
        val picker=Probe();val mode=Probe()
        var showToggle by mutableStateOf(true)
        ComposeHost(writer,420,260).use { host ->
            host.mount {
                val family=remember { CaseDefaults.font(writer) }
                MaterialTheme(colorScheme=if(c.dark)darkColorScheme() else lightColorScheme(),
                    typography=Typography(fontFamily=family), motionScheme=MotionScheme.expressive()) {
                    Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                        CompositionLocalProvider(
                            LocalCursorBlinkEnabled provides false,
                            LocalLayoutDirection provides if(c.rtl)LayoutDirection.Rtl else LayoutDirection.Ltr,
                        ) {
                            val shapes=TimePickerDefaults.shapes()
                            // SideControlColumn fixes height only. Keep the mode content's
                            // natural width instead of stretching it to all remaining row space.
                            val toggle:@Composable ()->Unit={Box(contentAlignment=Alignment.Center) {
                                Box(mode.modifier().size(c.toggleWidth.dp,24.dp).background(Color.Magenta))
                            }}
                            if(c.kind=="input") {
                                if(showToggle)TimeInput(state,shapes,toggle,picker.modifier())
                                else TimeInput(state,shapes,picker.modifier())
                            } else {
                                if(showToggle)TimeScroll(state,shapes,toggle,picker.modifier())
                                else TimeScroll(state,shapes,picker.modifier())
                            }
                        }
                    }
                }
            };host.frame(0)
            // The fixed Core ToggleableNode shares its layout node with the actual button background.
            fun toggles(layout:Any):List<Any> {
                val head=checkNotNull(field(checkNotNull(field(layout,"nodes")),"head"))
                val own=generateSequence(head){field(it,"child")}.filter { it.javaClass.simpleName=="ToggleableNode" }.toList()
                val children=layout.javaClass.methods.single { it.name.startsWith("getChildren$")&&it.parameterCount==0 }.invoke(layout) as List<*>
                return own+children.flatMap { toggles(checkNotNull(it)) }
            }
            fun periodNodes()=toggles(checkNotNull(field(checkNotNull(picker.coordinates),"layoutNode")))
            fun coordinates(node:Any)=checkNotNull(field(node,"coordinator")) as LayoutCoordinates
            fun namedSelectionGroup(layout:Any):String? {
                val semantics=field(layout,"_semanticsConfiguration") as SemanticsConfiguration?
                if(semantics?.contains(SemanticsProperties.SelectableGroup)==true && semantics.contains(SemanticsProperties.ContentDescription))
                    semantics[SemanticsProperties.ContentDescription].singleOrNull()?.let { return it }
                val children=layout.javaClass.methods.single { it.name.startsWith("getChildren$")&&it.parameterCount==0 }.invoke(layout) as List<*>
                return children.firstNotNullOfOrNull { namedSelectionGroup(checkNotNull(it)) }
            }
            fun sample(id:String) {
                val points=mutableListOf(ProbePoint("picker","time-picker",null,listOf(
                    number("hour",state.hour.toDouble(),"hour",definition="time-picker.selected-hour"),
                    number("minute",state.minute.toDouble(),"minute",definition="time-picker.selected-minute"),
                    text("periodGroup",namedSelectionGroup(checkNotNull(field(checkNotNull(picker.coordinates),"layoutNode"))).orEmpty()))))
                // The requested value can precede composition. Observe the attached content;
                // a removed mode's old coordinates must never be read as a live layout.
                if(mode.coordinates?.isAttached==true)points.add(ProbePoint("mode","mode-toggle","picker",mode.geometry(physicalCorners=true)))
                periodNodes().forEachIndexed { index,node ->
                    val coords=coordinates(node)
                    val semantics=checkNotNull(field(checkNotNull(field(coords,"layoutNode")),"_semanticsConfiguration")) as SemanticsConfiguration
                    points.add(ProbePoint(if(index==0)"am" else "pm","period","picker",picker.geometry(coords,physicalCorners=true)+
                        flag("selected",semantics[SemanticsProperties.Selected],definition="time-picker.period.selected")))
                }
                writer.submit(host.snapshot(id,id,points))
            }
            val frameGrid = FrameGrid(host)
            fun times(vararg values:Long){values.forEach{frameGrid.advanceTo(it);host.draw();sample("time-$it")}}
            fun input(time:Long,action:String) {
                frameGrid.advanceTo(time)
                val coords=coordinates(periodNodes().last())
                val point=Offset(if(c.action.endsWith("edge"))-3f*ComposeHost.RenderScale else coords.size.width/2f,coords.size.height/2f)
                val position=coords.localToWindow(point)
                if(c.action.startsWith("touch-")) {
                    host.scene.sendPointerEvent(if(action=="down")PointerEventType.Press else PointerEventType.Release,
                        position,timeMillis=1000+time/1000,type=PointerType.Touch)
                    host.scheduler.runCurrent()
                    val dip=position/ComposeHost.RenderScale.toFloat()
                    writer.record(time,"input","touch $action (${dip.x},${dip.y})", buildJsonObject {
                        put("action",action);put("x",dip.x);put("y",dip.y);put("unit","dip");put("space","scene");put("pointerType","touch")
                    })
                } else host.input(action,position/ComposeHost.RenderScale.toFloat())
                host.draw();sample("$action-$time")
            }
            sample("initial")
            if(c.action=="none")return
            if(c.action=="clock-format") {
                frameGrid.advanceTo(33000);state=TimePickerState(state.hour,state.minute,true);host.draw();sample("show-24h");times(48000,64000)
                frameGrid.advanceTo(97000);state=TimePickerState(state.hour,state.minute,false);host.draw();sample("show-12h");times(112000,320000)
                return
            }
            if(c.action=="remove") {
                frameGrid.advanceTo(33000);showToggle=false;host.draw();sample("removed");times(64000)
                frameGrid.advanceTo(97000);showToggle=true;host.draw();sample("restored");times(112000,320000);return
            }
            input(33000,"down");times(64000);input(97000,"up");times(112000,160000,320000,640000)
            input(657000,"down");input(689000,"up");times(800000,1024000)
        }
    }
}
