@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class, androidx.compose.material3.ExperimentalMaterial3Api::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class TimePickerStateConfig(val clock24:Boolean, val vibrant:Boolean)

@ParitySuite("time-picker-state")
class TimePickerStateCases {
    @ParityScenario("switch") suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<TimePickerStateConfig>()
        val state=TimePickerState(14,30,c.clock24)
        var dial by mutableStateOf(false)
        var scroll by mutableStateOf(false)
        val picker=Probe()
        ComposeHost(writer,480,580).use { host ->
            host.mount {
                val family=remember { CaseDefaults.font(writer) }
                MaterialTheme(colorScheme=lightColorScheme(),typography=Typography(fontFamily=family)) {
                    Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                        if(scroll) TimeScroll(state,TimePickerDefaults.shapes(),picker.modifier())
                        else if(dial) {
                            if(c.vibrant)TimePicker(state,TimePickerDefaults.shapes(),picker.modifier(),layoutType=TimePickerLayoutType.Vertical)
                            else TimePicker(state,picker.modifier(),layoutType=TimePickerLayoutType.Vertical)
                        } else {
                            if(c.vibrant)TimeInput(state,TimePickerDefaults.shapes(),picker.modifier())
                            else TimeInput(state,picker.modifier())
                        }
                    }
                }
            };host.frame(0)
            fun semantics(node:Any):List<SemanticsConfiguration> {
                val own=field(node,"_semanticsConfiguration") as SemanticsConfiguration?
                val children=node.javaClass.methods.single { it.name.startsWith("getChildren$")&&it.parameterCount==0 }.invoke(node) as List<*>
                return listOfNotNull(own)+children.flatMap { semantics(checkNotNull(it)) }
            }
            fun editor()=semantics(checkNotNull(field(checkNotNull(picker.coordinates),"layoutNode"))).single {
                it.getOrElse(SemanticsProperties.Focused){false}&&it.contains(SemanticsProperties.EditableText)
            }
            fun setText(value:String) { check(checkNotNull(editor()[SemanticsActions.SetText].action).invoke(AnnotatedString(value))) }
            fun sample(id:String) {
                val data=mutableListOf(number("hour",state.hour.toDouble(),"hour"),number("minute",state.minute.toDouble(),"minute"),
                    number("hourInput",state.hourInput.toDouble(),"hour"),number("minuteInput",state.minuteInput.toDouble(),"minute"),
                    flag("valid",state.isInputValid),text("selection",if(state.selection==TimePickerSelectionMode.Hour)"hour" else "minute"))
                if(!dial && !scroll)data.add(text("editor",editor()[SemanticsProperties.EditableText].text))
                writer.submit(host.snapshot(id,id,listOf(ProbePoint("picker","time-entry",null,picker.geometry()+data)),image=dial))
            }
            var time=0L
            fun change(id:String,action:()->Unit) {
                time+=16000;host.advanceTo(time);action();writer.record(time,"mutation",id)
                host.draw();host.frame(time);sample(id)
            }
            sample("initial")
            change("invalid-hour"){setText("99")}
            change("select-minute"){state.selection=TimePickerSelectionMode.Minute}
            change("invalid-minute"){setText("78")}
            change("dial"){dial=true}
            change("correct-minute"){state.minute=45}
            change("select-hour"){state.selection=TimePickerSelectionMode.Hour}
            change("new-editor"){dial=false}
            change("correct-hour"){setText("01")}
            change("invalid-minute-again"){setText("79")}
            change("scroll"){scroll=true}
            change("after-scroll"){scroll=false}
        }
    }
}
