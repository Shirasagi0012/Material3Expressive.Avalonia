@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.LayoutCoordinates
import androidx.compose.ui.platform.*
import androidx.compose.ui.unit.*
import androidx.compose.ui.semantics.*
import androidx.compose.ui.state.ToggleableState
import kotlinx.serialization.Serializable

@Serializable data class TimePickerPointerConfig(val action:String="tap",val clock24:Boolean=true,val rtl:Boolean=false,val expressive:Boolean=true,val fixedInputs:Boolean=true,val vibrant:Boolean=false,val horizontal:Boolean=false)

@ParitySuite("time-picker-pointer")
class TimePickerPointerCases {
    @ParityScenario("pointer") suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<TimePickerPointerConfig>()
        val state=TimePickerState(0,if(c.action=="field-transition")30 else 0,c.clock24)
        if(c.action.startsWith("minute"))state.selection=TimePickerSelectionMode.Minute
        val probe=Probe()
        ComposeHost(writer,if(c.horizontal)700 else 360,480).use { host ->
            host.mount {
                val family=remember { CaseDefaults.font(writer) }
                val typography=Typography().let { if(c.fixedInputs) it.copy(
                    displayLarge=it.displayLarge.copy(fontFamily=family),
                    bodyLarge=it.bodyLarge.copy(fontFamily=family),
                    titleMedium=it.titleMedium.copy(fontFamily=family)) else it }
                MaterialTheme(colorScheme=lightColorScheme(),typography=typography,motionScheme=if(c.expressive)MotionScheme.expressive()else MotionScheme.standard()) {
                    Column(Modifier.fillMaxSize().background(Color.White)) {
                        CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl)LayoutDirection.Rtl else LayoutDirection.Ltr) {
                            val layout=if(c.horizontal)TimePickerLayoutType.Horizontal else TimePickerLayoutType.Vertical
                            if(c.vibrant)TimePicker(state,TimePickerDefaults.shapes(),probe.modifier().padding(16.dp),layoutType=layout)
                            else TimePicker(state,probe.modifier().padding(16.dp),layoutType=layout)
                        }
                    }
                }
            };host.frame(0)
            val clock = ClockProbe(probe)
            val coordinates = clock.coordinates
            // Observe the same PM toggle used for actual input. Layout order is absolute
            // even when the surrounding clock is RTL.
            val pm = if (c.action == "period" || c.action == "period-hover") {
                fun toggles(layout: Any): List<Any> {
                    val head = checkNotNull(field(checkNotNull(field(layout, "nodes")), "head"))
                    val own = generateSequence(head) { field(it, "child") }
                        .filter { it.javaClass.simpleName == "ToggleableNode" }.toList()
                    return own + layoutChildren(layout).flatMap(::toggles)
                }
                val root = checkNotNull(field(checkNotNull(probe.coordinates), "layoutNode"))
                checkNotNull(field(toggles(root).last(), "coordinator")) as LayoutCoordinates
            } else null
            fun sample(id:String) {
                val labels = clock.labels
                val selected=labels.filter { it.getOrElse(SemanticsProperties.Selected){false} }.map { it[SemanticsProperties.TraversalIndex].toInt() }.sorted().joinToString(",")
                val angle = clock.angle
                val picker = ProbePoint("picker","time-picker",null,listOf(
                    number("hour",state.hour.toDouble(),"hour",definition="time-picker.selected-hour"),
                    number("minute",state.minute.toDouble(),"minute",definition="time-picker.selected-minute"),
                    text("selection",if(state.selection==TimePickerSelectionMode.Hour)"hour" else "minute",definition="time-picker.selection"),
                    number("angle",angle,"radian",category="motion",definition="time-picker.selector.current-angle"),
                    number("labelCount",labels.size.toDouble(),"count",definition="time-picker.composed-label-count"),
                    text("selectedTicks",selected,definition="time-picker.selector.selected-ticks"),
                    text("digits",clock.digits,definition="time-picker.selector.visible-digits")))
                val period = pm?.let {
                    val node = checkNotNull(field(it, "layoutNode"))
                    val semantics = checkNotNull(cachedSemantics(node))
                    val outer = checkNotNull(field(checkNotNull(field(node, "nodes")), "outerCoordinator"))
                    val elevation = generateSequence(outer) { coordinator -> field(coordinator, "wrapped") }
                        .mapNotNull { coordinator -> field(coordinator, "layer") }
                        .maxOf { layer -> ownedGraphicsLayer(layer).shadowElevation.toDouble() }
                    ProbePoint("pm", "toggle-button", "picker", listOf(
                        flag("checked", semantics[SemanticsProperties.ToggleableState] == ToggleableState.On, definition = "toggle-button.checked"),
                        flag("focused", semantics.getOrElse(SemanticsProperties.Focused) { false }, definition = "button.focused"),
                        number("shadowElevation", elevation / ComposeHost.RenderScale, category = "motion", definition = "button.shadow-elevation"),
                        buttonStateLayer(node)))
                }
                writer.submit(host.snapshot(id, id, listOfNotNull(picker, period)))
            }
            val frameGrid = FrameGrid(host)
            fun input(time:Long,action:String,x:Float,y:Float){frameGrid.advanceTo(time);host.input(action,coordinates.localToWindow(Offset(x,y)*ComposeHost.RenderScale.toFloat())/ComposeHost.RenderScale.toFloat());host.draw();sample("$action-$time")}
            fun times(vararg values:Long){values.forEach{frameGrid.advanceTo(it);host.draw();sample("time-$it")}}
            sample("initial")
            if (c.action == "invoke") {
                frameGrid.advanceTo(33000)
                val right = clock.labels.single { it[SemanticsProperties.TraversalIndex] == 4f }
                check(right[SemanticsActions.OnClick].action!!.invoke())
                host.draw(); sample("invoke")
                times(48000, 64000, 144000, 160000, 320000, 640000)
                return
            }
            if (pm != null) {
                fun periodInput(time:Long,action:String) {
                    frameGrid.advanceTo(time);host.input(action,pm.localToWindow(Offset(pm.size.width/2f,pm.size.height/2f))/ComposeHost.RenderScale.toFloat())
                    host.draw();sample("$action-$time")
                }
                if (c.action == "period-hover") periodInput(1000, "move")
                periodInput(33000,"down");times(64000);periodInput(97000,"up")
                times(112000,160000,208000,320000,640000)
                periodInput(657000,"down");periodInput(689000,"up");times(800000,1024000)
                return
            }
            if(c.action in listOf("reject","field-transition")) {frameGrid.advanceTo(1000);state.hour=0;state.minute=30;state.selection=TimePickerSelectionMode.Minute;host.draw();times(16000,32000)}
            input(33000,"down",229f,128f)
            if (c.action == "quick-tap" || c.action == "quick-drag") {
                val drag = c.action == "quick-drag"
                if (drag) input(34000,"move",200f,200f)
                input(35000,"up",if (drag) 200f else 229f,if (drag) 200f else 128f)
                times(48000,160000,480000,1024000)
                input(1041000,"down",128f,229f)
                input(1043000,"up",128f,229f)
                times(1056000,1280000,1600000,2080000)
                return
            }
            if(c.action in listOf("drag","minute-drag","rings","release-jump")) {
                input(49000,"move",if(c.action=="rings")197f else 228f,if(c.action=="rings")128f else 140f)
                times(64000)
                if(c.action=="rings")input(81000,"move",229f,128f)else input(81000,"move",200f,200f)
            }
            if(c.action=="minute-release-jump") {
                input(49000,"move",228f,140f)
                input(97000,"up",128f,229f)
            } else {
                val stationaryRelease=c.action in listOf("drag","minute-drag")
                input(97000,"up",if(stationaryRelease)200f else 229f,if(stationaryRelease)200f else 128f)
            }
            times(112000,160000)
            if(c.action=="interrupt"){input(177000,"down",128f,229f);input(193000,"up",128f,229f)}
            if(c.action=="selection-reverse") {
                frameGrid.advanceTo(177000);state.selection=TimePickerSelectionMode.Minute;host.draw();sample("select-minute");times(208000)
                frameGrid.advanceTo(225000);state.selection=TimePickerSelectionMode.Hour;host.draw();sample("select-hour")
            }else times(208000)
            times(320000,480000,640000,800000,1024000)
        }
    }
}
