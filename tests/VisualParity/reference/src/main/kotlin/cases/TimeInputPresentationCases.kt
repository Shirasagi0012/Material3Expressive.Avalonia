@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class,androidx.compose.material3.ExperimentalMaterial3Api::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.remember
import androidx.compose.ui.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class TimeInputPresentationConfig(val vibrant:Boolean=false,val clock24:Boolean=false,
    val dark:Boolean=false,val dynamic:Boolean=false,val error:Boolean=false,val action:String="selection",
    val culture:String?="en-US",val defaultFont:Boolean=false,val fixedInputs:Boolean=false)

@ParitySuite("time-input-presentation")
class TimeInputPresentationCases {
    @ParityScenario("presentation") suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<TimeInputPresentationConfig>()
        val previousLocale=java.util.Locale.getDefault()
        try {
            if(c.culture!=null)java.util.Locale.setDefault(java.util.Locale.forLanguageTag(c.culture))
            val state=TimePickerState(2,30,c.clock24);val picker=Probe()
            ComposeHost(writer,420,280).use { host ->
                host.mount {
                    val family=remember { CaseDefaults.font(writer) }
                    MaterialTheme(colorScheme=if(c.dark)darkColorScheme() else lightColorScheme(),
                        typography=if(c.defaultFont)Typography() else Typography(fontFamily=family),
                        motionScheme=if(c.fixedInputs) MotionScheme.expressive() else MaterialTheme.motionScheme) {
                        Box(Modifier.fillMaxSize().background(Color.White).padding(16.dp)) {
                            if(c.vibrant)TimeInput(state,TimePickerDefaults.shapes(),picker.modifier())
                            else TimeInput(state,picker.modifier())
                        }
                    }
                };host.frame(0)
                // Read the actual fixed Core layout-node semantics, including its editor action.
                fun all()=semanticsUnder(picker.coordinates)
                fun editor()=all().single { it.getOrElse(SemanticsProperties.Focused){false}&&it.contains(SemanticsProperties.EditableText) }
                fun sample(id:String) {
                    val edit=editor()
                    val errors=all().filter { it.getOrElseNullable(SemanticsProperties.LiveRegion){null}==LiveRegionMode.Polite }.mapIndexed { index, config ->
                        val layouts=mutableListOf<TextLayoutResult>()
                        check(checkNotNull(config[SemanticsActions.GetTextLayoutResult].action).invoke(layouts))
                        val layout=layouts.single();val style=layout.layoutInput.style
                        ProbePoint("error-$index","supporting-error","picker",listOf(
                            text("content",layout.layoutInput.text.text,"text"),
                            number("fontSize",style.fontSize.value.toDouble(),"sp",category="text"),
                            number("lineHeight",style.lineHeight.value.toDouble(),"sp",category="text"),
                            number("lineCount",layout.lineCount.toDouble(),"count",category="text"),
                            number("layoutHeight",layout.size.height.toDouble()/ComposeHost.RenderScale,"dip",category="text"),
                            text("requestedFont",style.fontFamily.toString(),"text",definition="compose.requested-font-family")))
                    }
                    val selector = if (c.action == "digits") {
                        val nodes = all()
                        val number = nodes.single { node -> node.getOrNull(SemanticsProperties.Text).orEmpty()
                            .any { value -> value.text.any(Char::isDigit) && value.text.none(Char::isLetter) } }
                        val button = nodes.single { it.getOrNull(SemanticsProperties.Role) == Role.RadioButton &&
                            it.contains(SemanticsProperties.ContentDescription) }
                        listOf(ProbePoint("editor-label", "accessibility", "editor", listOf(
                            text("name", edit.getOrNull(SemanticsProperties.ContentDescription).orEmpty().joinToString()))),
                            ProbePoint("selector", "time-selector", "picker", listOf(
                            text("text", number[SemanticsProperties.Text].single().text),
                            text("action", button[SemanticsProperties.ContentDescription].single()),
                            text("valueDescription", number[SemanticsProperties.ContentDescription].single()))))
                    } else emptyList()
                    val range = if (c.action == "automation") {
                        val selection = edit[SemanticsProperties.TextSelectionRange]
                        listOf(ProbePoint("range", "selection", "editor", listOf(
                            number("start", selection.start.toDouble(), "utf16"),
                            number("end", selection.end.toDouble(), "utf16"))))
                    } else emptyList()
                    writer.submit(host.snapshot(id,id,listOf(
                        ProbePoint("picker","time-input",null,picker.geometry()+listOf(
                            text("selection",if(state.selection==TimePickerSelectionMode.Hour)"hour" else "minute",definition="time-picker.selection"),
                            number("hour",state.hour.toDouble(),"hour",definition="time-picker.selected-hour"),
                            number("minute",state.minute.toDouble(),"minute",definition="time-picker.selected-minute"),
                            flag("valid",state.isHourInputValid&&state.isMinuteInputValid,definition="time-input.valid"),
                            number("liveErrors",all().count { it.getOrElseNullable(SemanticsProperties.LiveRegion){null}==LiveRegionMode.Polite }.toDouble(),"count",definition="time-input.visible-polite-errors"))),
                        ProbePoint("editor","time-editor","picker",listOf(
                            flag("focused",edit[SemanticsProperties.Focused],definition="time-input.editor-focused"),
                            text("text",edit[SemanticsProperties.EditableText].text,definition="time-input.editor-text"))))+selector+errors+range,image=!c.dynamic))
                }
                fun setText(value:String) { check(checkNotNull(editor()[SemanticsActions.SetText].action).invoke(AnnotatedString(value))) }
                var time=0L
                fun change(id:String,action:()->Unit) {
                    time+=16000;host.advanceTo(time);action();writer.record(time,"mutation",id)
                    host.draw();host.frame(time);sample(id)
                }
                if (c.action == "automation") {
                    change("invalid-hour") { setText("99") }
                    change("reject-letter") { setText("x") }
                    return
                }
                if(c.error)change("invalid-hour"){setText("99")}else sample("initial")
                if(!c.dynamic)return
                if (c.action == "digits") {
                    change("minute"){state.selection=TimePickerSelectionMode.Minute}
                    change("mixed-draft"){setText("۴5")}
                    change("reject-letter"){setText("x")}
                    change("invalid-draft"){setText("٧٥")}
                    change("switch-locale"){
                        java.util.Locale.setDefault(java.util.Locale.forLanguageTag(if(c.culture=="ar-EG")"fa-IR" else "ar-EG"))
                        state.hour=5
                    }
                    change("show-hour"){state.selection=TimePickerSelectionMode.Hour}
                    change("show-minute-draft"){state.selection=TimePickerSelectionMode.Minute}
                    change("negative"){setText("-1")}
                    change("negative-selector"){state.selection=TimePickerSelectionMode.Hour}
                    change("external-minute"){state.minute=8}
                    change("updated-minute"){state.selection=TimePickerSelectionMode.Minute}
                    return
                }
                if(c.action=="editing") {
                    change("select-minute"){state.selection=TimePickerSelectionMode.Minute}
                    listOf("007","0001","-1","75","100","hello","١","１２","05").forEach { value ->
                        change("replace-"+when(value){"-1"->"negative";"١"->"arabic";"１２"->"fullwidth";else->value}){setText(value)}
                    }
                    return
                }
                change("invalid-hour"){setText("99")}
                change("minute-selection"){state.selection=TimePickerSelectionMode.Minute}
                change("invalid-minute"){setText("75")}
                if(c.action=="external") {
                    change("external-hour"){state.hour=5}
                    change("hour-selection"){state.selection=TimePickerSelectionMode.Hour}
                    change("external-minute"){state.minute=45}
                    change("minute-selection-again"){state.selection=TimePickerSelectionMode.Minute}
                    return
                }
                change("hour-draft"){state.selection=TimePickerSelectionMode.Hour}
                change("correct-hour"){setText("01")}
                change("correct-minute"){setText("05")}
                repeat(32){time+=16000;host.frame(time)};sample("settled")
            }
        } finally { java.util.Locale.setDefault(previousLocale) }
    }
}
