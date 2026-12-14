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
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class TimeSideControlConfig(val kind:String="input",val clock24:Boolean=false,
    val rtl:Boolean=false,val dark:Boolean=false,val templateOnly:Boolean=false,val action:String="none",
    val fixedInputs:Boolean=false)

@ParitySuite("time-picker-side-control")
class TimeSideControlCases {
    @ParityScenario("side-control") suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<TimeSideControlConfig>()
        var state by mutableStateOf(TimePickerState(2,30,c.clock24))
        val picker=Probe();val mode=Probe()
        var showToggle by mutableStateOf(true)
        ComposeHost(writer,420,260).use { host ->
            host.mount {
                val typography = if (c.fixedInputs) Typography(fontFamily = remember { CaseDefaults.font(writer) })
                    else MaterialTheme.typography
                MaterialTheme(
                    colorScheme = if (c.dark) darkColorScheme() else lightColorScheme(),
                    typography = typography,
                    motionScheme = if (c.fixedInputs) MotionScheme.expressive() else MaterialTheme.motionScheme
                ) {
                    Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                        CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl)LayoutDirection.Rtl else LayoutDirection.Ltr) {
                            val shapes=TimePickerDefaults.shapes()
                            val toggle:@Composable ()->Unit={Box(Modifier.fillMaxSize(),contentAlignment=Alignment.Center) {
                                Box(mode.modifier().size(24.dp).background(Color.Magenta))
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
                return own+layoutChildren(layout).flatMap(::toggles)
            }
            fun periodNodes()=toggles(checkNotNull(field(checkNotNull(picker.coordinates),"layoutNode")))
            fun coordinates(node:Any)=checkNotNull(field(node,"coordinator")) as LayoutCoordinates
            fun namedSelectionGroup(layout:Any):String? {
                val semantics=cachedSemantics(layout)
                if(semantics?.contains(SemanticsProperties.SelectableGroup)==true && semantics.contains(SemanticsProperties.ContentDescription))
                    semantics[SemanticsProperties.ContentDescription].singleOrNull()?.let { return it }
                return layoutChildren(layout).firstNotNullOfOrNull(::namedSelectionGroup)
            }
            // ScrollField gives its selected page a semantic flag. Read the rendered
            // label underneath it, independently from the time state's numeric value.
            fun selectedLabels(node: Any, selected: Boolean = false): List<String> {
                val semantics = cachedSemantics(node)
                val active = selected || semantics?.getOrNull(SemanticsProperties.Selected) == true
                val labels = if (active) semantics?.getOrNull(SemanticsProperties.Text).orEmpty()
                    .map { it.text }.filter { it.isNotEmpty() && it.all(Char::isDigit) } else emptyList()
                return labels + layoutChildren(node).flatMap { selectedLabels(it, active) }
            }
            fun sample(id:String) {
                val points=mutableListOf(ProbePoint("picker","time-picker",null,listOf(
                    number("hour",state.hour.toDouble(),"hour",definition="time-picker.selected-hour"),
                    number("minute",state.minute.toDouble(),"minute",definition="time-picker.selected-minute"),
                    text("periodGroup",namedSelectionGroup(checkNotNull(field(checkNotNull(picker.coordinates),"layoutNode"))).orEmpty()))))
                if (c.fixedInputs && c.kind == "scroll") {
                    val labels = selectedLabels(checkNotNull(field(checkNotNull(picker.coordinates), "layoutNode")))
                    check(labels.size == 2) { "Expected both selected time labels, found $labels" }
                    points.add(ProbePoint("numbers", "time-scroll", "picker", listOf(
                        text("digits", labels.joinToString(":"), definition = "time-scroll.selected-labels"))))
                }
                if (c.fixedInputs && c.kind == "input") {
                    // VisibleModifier measures both editors but places just the active one.
                    fun placedEditors(node: Any): List<SemanticsConfiguration> {
                        if (node.javaClass.getMethod("isPlaced").invoke(node) != true) return emptyList()
                        val own = cachedSemantics(node)?.takeIf { it.contains(SemanticsProperties.EditableText) }
                        return listOfNotNull(own) + layoutChildren(node).flatMap(::placedEditors)
                    }
                    val editor = placedEditors(checkNotNull(field(checkNotNull(picker.coordinates), "layoutNode"))).single()
                    val layouts = mutableListOf<TextLayoutResult>()
                    check(checkNotNull(editor[SemanticsActions.GetTextLayoutResult].action).invoke(layouts))
                    val layout = layouts.single()
                    val scale = ComposeHost.RenderScale.toDouble()
                    points.add(ProbePoint("editor", "time-editor", "picker", listOf(
                        flag("focused", editor.getOrNull(SemanticsProperties.Focused) == true, definition = "time-input.editor-focused"),
                        text("text", layout.layoutInput.text.text, definition = "time-input.editor-text"),
                        number("height", (layout.getLineBottom(0) - layout.getLineTop(0)) / scale, "dip", definition = "time-input.line-height"),
                        number("baseline", layout.firstBaseline / scale, "dip", definition = "time-input.first-baseline"))))
                }
                // The requested value can precede composition. Observe the attached content;
                // a removed mode's old coordinates must never be read as a live layout.
                if(mode.coordinates?.isAttached==true)points.add(ProbePoint("mode","mode-toggle","picker",mode.geometry()))
                periodNodes().forEachIndexed { index,node ->
                    val coords=coordinates(node)
                    val semantics=checkNotNull(cachedSemantics(checkNotNull(field(coords,"layoutNode"))))
                    points.add(ProbePoint(if(index==0)"am" else "pm","period","picker",picker.geometry(coords)+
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
                    host.sendTouchPx(if(action=="down")PointerEventType.Press else PointerEventType.Release, position)
                    host.scheduler.runCurrent();writer.record(time,"input","touch $action (${position.x/ComposeHost.RenderScale},${position.y/ComposeHost.RenderScale})")
                } else host.input(action,position/ComposeHost.RenderScale.toFloat())
                host.draw();sample("$action-$time")
            }
            sample("initial")
            if(c.action=="none")return
            if(c.action=="clock-format") {
                frameGrid.advanceTo(33000);state=TimePickerState(state.hour,state.minute,true);host.draw();sample("show-24h");times(64000)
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
