@file:OptIn(androidx.compose.material3.adaptive.ExperimentalMaterial3AdaptiveApi::class, androidx.compose.ui.InternalComposeUiApi::class)
package parity

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.material3.adaptive.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import kotlinx.serialization.Serializable

@Serializable data class LevitatedScrimConfig(val dismiss: Boolean, val customColor: Boolean)
@ParitySuite("levitated-pane-scrim")
class LevitatedPaneScrimCases {
    @ParityScenario("click")
    suspend fun capture(writer: CaptureWriter) {
        val c = writer.readConfig<LevitatedScrimConfig>()
        var visible by mutableStateOf(true)
        var dismissals = 0
        var clicks = 0
        ComposeHost(writer, 120, 80).use { host ->
            host.mount {
                Box(Modifier.fillMaxSize()) {
                    Box(Modifier.fillMaxSize().background(Color.White).clickable(interactionSource=null, indication=null) { clicks++ })
                    if (visible) {
                        val color = if (c.customColor) Color(0x800000ff) else LevitatedPaneScrimDefaults.Color
                        if (c.dismiss) LevitatedPaneScrim(color=color, onClick={ dismissals++; visible=false })
                        else LevitatedPaneScrim(color=color)
                    }
                }
            }
            for (i in 0..6) {
                val time = i * 16000L
                host.advanceTo(time)
                val point = Offset(24f,40f)
                when (i) {
                    1 -> host.input("move",point)
                    2,5 -> host.input("down",point)
                    3,6 -> host.input("up",point)
                }
                host.frame(time)
                writer.submit(host.snapshot("frame-$i","frame-$i",listOf(ProbePoint("scrim","overlay",null,listOf(
                    number("dismissals",dismissals.toDouble(),"count"),number("backgroundClicks",clicks.toDouble(),"count"))))))
            }
        }
    }
}
