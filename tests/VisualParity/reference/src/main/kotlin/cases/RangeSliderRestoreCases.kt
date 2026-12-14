@file:OptIn(androidx.compose.material3.ExperimentalMaterial3Api::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.LocalSaveableStateRegistry
import androidx.compose.runtime.saveable.SaveableStateRegistry
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.unit.dp
import kotlinx.serialization.Serializable

@Serializable data class RangeRestoreConfig(val rtl: Boolean, val reconfigure: Boolean)

@ParitySuite("range-slider-restore")
class RangeSliderRestoreCases {
    @ParityScenario("restore")
    suspend fun restore(writer: CaptureWriter) {
        val c = writer.readConfig<RangeRestoreConfig>()
        ComposeHost(writer, 280, 100).use { host ->
            var registry = SaveableStateRegistry(null) { true }
            var recreated = false
            lateinit var state: RangeSliderState
            fun mount() = host.mount {
                MaterialTheme(colorScheme = lightColorScheme()) {
                    CompositionLocalProvider(LocalSaveableStateRegistry provides registry,
                        LocalLayoutDirection provides if (c.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr) {
                            val changed = recreated && c.reconfigure
                            state = rememberRangeSliderState(startValue = if (recreated) 3f else 1.25f, endValue = if (recreated) 6f else 8.75f,
                                steps = if (changed) 4 else 3, trackRange = if (changed) 2f..9f else 0f..10f)
                            Box(Modifier.fillMaxSize().background(Color.White), contentAlignment = Alignment.Center) {
                                RangeSlider(state = state, onValueChange = {
                                    state.startValue = it.start
                                    state.endValue = it.endInclusive
                                }, modifier = Modifier.width(200.dp))
                            }
                    }
                }
            }
            mount()
            host.frame(0)
            fun sample(id: String) = writer.submit(host.snapshot(id,id,listOf(ProbePoint("range","range-slider",null,listOf(
                number("start",state.startValue.toDouble(),"value"),number("end",state.endValue.toDouble(),"value"),
                number("min",state.trackRange.start.toDouble(),"value"),number("max",state.trackRange.endInclusive.toDouble(),"value"),
                number("steps",state.steps.toDouble(),"count"))))))
            val saved = registry.performSave()
            sample("initial")
            fun change(time: Long, id: String, action: () -> Unit) {
                host.advanceTo(time); action(); writer.record(time,"mutation",id); host.frame(time); sample(id)
            }
            change(16000,"edit"){state.startValue = 4f}
            change(32000,"restore"){host.mount { }; registry = SaveableStateRegistry(saved) { true }; recreated = true; mount()}
            change(48000,"snap"){state.endValue = 7f}
        }
    }
}
