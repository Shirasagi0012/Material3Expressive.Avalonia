@file:OptIn(androidx.compose.ui.InternalComposeUiApi::class,androidx.compose.material3.ExperimentalMaterial3Api::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.focus.*
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.*
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.semantics.*
import androidx.compose.ui.unit.*
import kotlinx.serialization.Serializable

@Serializable data class TimePickerKeyboardConfig(val clock24:Boolean=false,val rtl:Boolean=false,val culture:String?=null,val fixedInputs:Boolean=false)

@ParitySuite("time-picker-keyboard")
class TimePickerKeyboardCases {
    @ParityScenario("keyboard") suspend fun capture(writer:CaptureWriter) {
        val c=writer.readConfig<TimePickerKeyboardConfig>()
        val previous = java.util.Locale.getDefault()
        try {
            if (c.culture != null) java.util.Locale.setDefault(java.util.Locale.forLanguageTag(c.culture))
            captureKeyboard(writer, c)
        } finally { java.util.Locale.setDefault(previous) }
    }
    private suspend fun captureKeyboard(writer:CaptureWriter, c:TimePickerKeyboardConfig) {
        val state=TimePickerState(11,55,c.clock24);val probe=Probe();var focus:FocusManager?=null
        var nextControlFocused=false
        ComposeHost(writer,360,480).use { host ->
            host.mount {
                val type = if (c.fixedInputs) Typography(fontFamily = remember { CaseDefaults.font(writer) }) else Typography()
                MaterialTheme(colorScheme=lightColorScheme(), typography = type) {
                    focus=LocalFocusManager.current
                    Column(Modifier.fillMaxSize().background(Color.White)) {
                        CompositionLocalProvider(LocalLayoutDirection provides if(c.rtl)LayoutDirection.Rtl else LayoutDirection.Ltr) {
                            TimePicker(state,probe.modifier().padding(16.dp),layoutType=TimePickerLayoutType.Vertical)
                        }
                        Button(onClick={},modifier=Modifier.onFocusChanged { nextControlFocused=it.isFocused }) { Text("After") }
                    }
                }
            };host.frame(0)
            val clock = if (c.fixedInputs) ClockProbe(probe) else null
            fun focusedTick(node:Any):Float? {
                val semantics=cachedSemantics(node)
                if(semantics?.getOrElse(SemanticsProperties.Focused){false}==true)
                    return semantics.getOrElse(SemanticsProperties.TraversalIndex){0f}
                return layoutChildren(node).firstNotNullOfOrNull(::focusedTick)
            }
            fun sample(id:String) {
                val root=checkNotNull(field(checkNotNull(probe.coordinates),"layoutNode"))
                val index=focusedTick(root)?:0f
                val points=mutableListOf(ProbePoint("picker","time-picker",null,listOf(
                    number("hour",state.hour.toDouble(),"hour",definition="time-picker.selected-hour"),
                    number("minute",state.minute.toDouble(),"minute",definition="time-picker.selected-minute"),
                    number("focusedTick",index.toDouble(),"index",definition="time-picker.focused-tick.one-based-or-zero"),
                    flag("nextControlFocused",nextControlFocused),
                    text("selection",if(state.selection==TimePickerSelectionMode.Hour)"hour" else "minute",definition="time-picker.selection"))))
                if (clock != null) points += ProbePoint("dial", "clock", "picker", listOf(
                    number("angle", clock.angle, "radian", category = "motion", definition = "time-picker.selector.current-angle"),
                    number("labelCount", clock.labels.size.toDouble(), "count", definition = "time-picker.composed-label-count"),
                    text("digits", clock.digits, definition = "time-picker.selector.visible-digits")))
                if (c.culture != null && id in listOf("initial", "settled")) {
                    val descriptions = sortedMapOf<Int,String>()
                    fun collect(node:Any, ancestorTick:Int?) {
                        val own=cachedSemantics(node)
                        val tick=own?.getOrNull(SemanticsProperties.TraversalIndex)?.toInt() ?: ancestorTick
                        if(tick != null && tick > 0) own?.getOrNull(SemanticsProperties.ContentDescription)?.singleOrNull()?.let { descriptions[tick]=it }
                        layoutChildren(node).forEach { collect(it,tick) }
                    }
                    collect(root,null)
                    check(descriptions.size == if (state.selection == TimePickerSelectionMode.Hour && c.clock24) 24 else 12)
                    points += ProbePoint("ticks","clock-labels","picker",listOf(text("descriptions",descriptions.values.joinToString("|"))))
                }
                writer.submit(host.snapshot(id,id,points))
            }
            var time=0L
            fun key(id:String,key:Key,shift:Boolean=false) {
                time+=16000;host.advanceTo(time)
                host.scene.sendKeyEvent(KeyEvent(key,KeyEventType.KeyDown,isShiftPressed=shift))
                host.scene.sendKeyEvent(KeyEvent(key,KeyEventType.KeyUp,isShiftPressed=shift))
                host.scheduler.runCurrent();host.draw()
                if (c.fixedInputs && id in listOf("activate-hour", "commit-hour", "activate-minute", "commit-settled"))
                    sample("$id-input")
                host.frame(time);sample(id)
            }
            sample("initial");checkNotNull(focus).moveFocus(FocusDirection.Next);host.draw()
            key("activate-hour",Key.Enter);key("next-ring",Key.DirectionRight);key("previous-ring",Key.DirectionUp)
            key("next-again",Key.DirectionDown);key("commit-hour",Key.Spacebar);key("leave-hour",Key.Tab)
            key("activate-minute",Key.Enter);key("minute-wrap",Key.DirectionRight);key("commit-minute",Key.Enter)
            key("back-to-minute",Key.Tab,true);key("reactivate-minute",Key.Enter);key("leave-minute",Key.Tab)
            fun settle(id:String) { repeat(32){time+=16000;host.frame(time)};sample(id) }
            settle("settled")
            checkNotNull(focus).clearFocus();checkNotNull(focus).moveFocus(FocusDirection.Next);checkNotNull(focus).moveFocus(FocusDirection.Next);host.draw()
            key("activate-settled",Key.Enter);key("wrap-settled",Key.DirectionRight);key("commit-settled",Key.Enter)
            key("return-to-minute",Key.Tab,true);settle("minute-selector-settled")
            key("reenter-after-settle",Key.Enter);settle("minute-tick-settled")
            key("leave-after-settle",Key.Tab);settle("after-clock-settled")
        }
    }
}
